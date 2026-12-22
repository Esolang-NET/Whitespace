#!/usr/bin/env python3
"""MCP Bundle (.mcpb) packaging helpers for the release workflows.

Subcommands:

  probe EXE
      Run the MCP server executable over stdio, perform initialize,
      tools/list, and one whitespace_run call, and print the results
      as JSON. Used directly for the Windows smoke test in the AOT
      jobs.

  pack --tag vX.Y.Z --executables DIR --output DIR --mcpb PATH
       [--icon icon.png] [--license LICENSE]
      Capture static responses from the linux-x64 standalone executable
      in DIR (named dotnet-whitespace-mcp-<tag>-linux-x64, as produced
      by the release workflow), then stage, validate, and pack one
      .mcpb bundle per RID into the output directory. Finally unpack
      the linux-x64 bundle and smoke-test it: actual initialize /
      tools/list must deep-equal the embedded static responses, and a
      whitespace_run call must produce the expected output.

  install-mcpb --dest DIR
      Download the pinned mcpb.cli NuGet package, verify its SHA-512
      against the hash pinned in this script, and install it as a
      dotnet tool into DIR from a local-only package source.

  registry-server-json --server-json PATH --output PATH
      --version X.Y.Z --asset RID=URL=FILE ...
      Copy server.json and append one registryType "mcpb" package per
      asset, with the asset download URL as identifier and the SHA-256
      of FILE as fileSha256. Fails unless exactly the four release RIDs
      are supplied and every file exists and is non-empty.

Only the Python standard library is required. Icon resizing to the
recommended 512x512 uses Pillow or ImageMagick when available and
otherwise ships the original icon (the mcpb validator then warns).
"""

import argparse
import base64
import hashlib
import http.client
import json
import os
import shutil
import struct
import subprocess
import sys
import queue
import re
import time
import tempfile
import urllib.request
import threading
import zipfile

TOOL = "dotnet-whitespace-mcp"

# Pinned mcpb.cli (Alexander Sklar, https://github.com/asklar/mcpb).
# The package hash is the NuGet catalog SHA-512; install-mcpb verifies
# the downloaded package against it and installs from a local-only
# source, since the tool runs in jobs holding release credentials.
MCPB_CLI_VERSION = "0.3.5"
MCPB_CLI_SHA512 = (
    "DQ7K7V6k6rv7Dhs0u1IxPAtV1COHxPiqLSOJWFXz5nJ/"
    "q2SdqVSAmDpIR+/1G4HAdbbbejn+oX+CxPibJ9HnQw=="
)
DISPLAY_NAME = "Whitespace (Esolang-NET)"
REPOSITORY_URL = "https://github.com/Esolang-NET/Whitespace"

# RID -> (mcpb compatibility platform, executable file name in bundle)
RIDS = {
    "win-x64": ("win32", f"{TOOL}.exe"),
    "linux-x64": ("linux", TOOL),
    "osx-x64": ("darwin", TOOL),
    "osx-arm64": ("darwin", TOOL),
}
HOST_RID = "linux-x64"
EXPECTED_TOOLS = ["whitespace_run", "whitespace_step", "whitespace_state"]

DESCRIPTION = (
    "Run, step, and inspect Whitespace (esolang) via bounded "
    "whitespace_run, whitespace_step, and whitespace_state MCP tools "
    "with state tokens. On platforms without "
    f"a bundle, run `dnx {TOOL}` instead."
)
LONG_DESCRIPTION = (
    "Use whitespace_run to execute Whitespace programs and verify their "
    "output, either from source or by passing back a result's stateToken "
    "as state to resume from that exact state. Use whitespace_step to "
    "inspect the machine state (program counter, stack, heap, call "
    "stack, next instruction) when debugging: re-execute up to a total "
    "step count, or resume from a stateToken incrementally. Use "
    "whitespace_state to decode a stateToken into its compact JSON "
    "contents without executing. Source is "
    "raw space/tab/linefeed by default; format \"stl\" selects visible "
    "S/T/L notation, \"symbols\" visible symbol notation, and an "
    "alphabet object {space, tab, linefeed} a custom alphabet. An "
    "alphabet is only an encoding, not program identity: state tokens "
    "embed canonical S/T/L source, so they resume with no "
    "format/alphabet argument and are interchangeable with the "
    "dotnet-whitespace CLI (step subcommand and root --state). "
    "Execution is one-shot and stateless, bounded by step, time, "
    "output, and resource limits. This bundle contains a standalone "
    "Native AOT executable for one platform; on any platform without a "
    f"bundle, run the same server with `dnx {TOOL}` (requires the .NET "
    "SDK) or install it with `dotnet tool install -g "
    f"{TOOL}`."
)


def fail(message):
    # Workflow commands are only parsed from stdout by GitHub Actions.
    print(f"::error::{message}", flush=True)
    sys.exit(1)


def probe(exe, extra_requests=()):
    """Run initialize + tools/list (+ extra requests) against exe.

    Returns {method: result} for initialize and tools/list, plus the
    list of extra results under "_extra".
    """
    requests = [
        {
            "jsonrpc": "2.0",
            "id": 1,
            "method": "initialize",
            "params": {
                "protocolVersion": "2025-06-18",
                "capabilities": {},
                "clientInfo": {"name": "mcpb-packaging", "version": "1.0.0"},
            },
        },
        {"jsonrpc": "2.0", "method": "notifications/initialized"},
        {"jsonrpc": "2.0", "id": 2, "method": "tools/list", "params": {}},
    ]
    next_id = 3
    for method, params in extra_requests:
        requests.append(
            {"jsonrpc": "2.0", "id": next_id, "method": method, "params": params}
        )
        next_id += 1

    proc = subprocess.Popen(
        [exe],
        stdin=subprocess.PIPE,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
        # The server speaks UTF-8 JSON; do not inherit the locale
        # encoding (cp1252 on Windows runners would fail on the
        # symbol-notation characters in tool descriptions).
        encoding="utf-8",
        bufsize=1,
    )
    stderr_lines = []

    def drain_stderr():
        for line in proc.stderr:
            stderr_lines.append(line.rstrip())

    thread = threading.Thread(target=drain_stderr, daemon=True)
    thread.start()
    stdout_lines = queue.Queue()

    def drain_stdout():
        for line in proc.stdout:
            stdout_lines.put(line)
        stdout_lines.put(None)

    threading.Thread(target=drain_stdout, daemon=True).start()
    results = {}
    extra = []
    try:
        for request in requests:
            try:
                proc.stdin.write(json.dumps(request, separators=(",", ":")) + "\n")
                proc.stdin.flush()
            except (BrokenPipeError, OSError):
                fail(
                    f"{exe} closed stdin waiting for {request['method']}; "
                    f"stderr: {stderr_lines}"
                )
            if "id" not in request:
                continue
            response = None
            while response is None:
                try:
                    line = stdout_lines.get(timeout=30)
                except queue.Empty:
                    proc.kill()
                    fail(
                        f"{exe} did not respond to {request['method']} within "
                        f"30s; stderr: {stderr_lines}"
                    )
                if not line:
                    fail(
                        f"{exe} closed stdout waiting for {request['method']}; "
                        f"stderr: {stderr_lines}"
                    )
                candidate = json.loads(line)
                if "id" not in candidate:
                    # Server-initiated notification; not our response.
                    continue
                if candidate["id"] != request["id"]:
                    fail(
                        f"unexpected response id for {request['method']}: "
                        f"{candidate}"
                    )
                response = candidate
            if "error" in response:
                fail(f"{request['method']} returned an error: {response['error']}")
            if request["method"] in ("initialize", "tools/list"):
                results[request["method"]] = response["result"]
            else:
                extra.append(response["result"])
    finally:
        try:
            proc.stdin.close()
        except Exception:
            pass
        try:
            proc.wait(timeout=10)
        except subprocess.TimeoutExpired:
            proc.kill()
            proc.wait(timeout=10)
    if proc.returncode != 0:
        fail(f"{exe} exited with {proc.returncode}; stderr: {stderr_lines}")
    results["_extra"] = extra
    return results


def check_server_identity(results, version=None):
    info = results["initialize"].get("serverInfo", {})
    if info.get("name") != TOOL:
        fail(f"serverInfo.name is {info.get('name')!r}, expected {TOOL!r}")
    if version is not None and info.get("version") != version:
        fail(
            f"serverInfo.version is {info.get('version')!r}, expected "
            f"{version!r} (release tag does not match the package version?)"
        )
    names = [tool["name"] for tool in results["tools/list"].get("tools", [])]
    if names != EXPECTED_TOOLS:
        fail(f"tools/list returned {names}, expected {EXPECTED_TOOLS}")


def png_size(path):
    with open(path, "rb") as f:
        header = f.read(24)
    if len(header) < 24 or header[:8] != b"\x89PNG\r\n\x1a\n":
        fail(f"{path} is not a PNG file")
    width, height = struct.unpack(">II", header[16:24])
    return width, height


def stage_icon(source, dest):
    """Copy the icon to dest, resized to 512x512 when a tool is handy."""
    if png_size(source) == (512, 512):
        shutil.copyfile(source, dest)
        return
    try:
        from PIL import Image

        with Image.open(source) as image:
            image.resize((512, 512), Image.LANCZOS).save(dest)
        return
    except Exception:
        pass
    for command in (["magick"], ["convert"]):
        exe = shutil.which(command[0])
        if exe:
            result = subprocess.run(
                [exe, source, "-resize", "512x512!", dest],
                capture_output=True,
                text=True,
            )
            if result.returncode == 0 and os.path.isfile(dest):
                return
    print(
        "::warning::Could not resize icon to 512x512 (no Pillow or "
        "ImageMagick); shipping the original icon.",
        flush=True,
    )
    shutil.copyfile(source, dest)


def build_manifest(rid, version, results, icon_size):
    platform, exe_name = RIDS[rid]
    tools = [
        {"name": tool["name"], "description": tool.get("description", "")}
        for tool in results["tools/list"]["tools"]
    ]
    return {
        "$schema": "https://raw.githubusercontent.com/modelcontextprotocol/mcpb/main/dist/mcpb-manifest-v0.3.schema.json",
        "manifest_version": "0.3",
        "name": TOOL,
        "display_name": DISPLAY_NAME,
        "version": version,
        "description": DESCRIPTION,
        "long_description": LONG_DESCRIPTION,
        "author": {"name": "Esolang-NET", "url": "https://github.com/Esolang-NET"},
        "repository": {"type": "git", "url": f"{REPOSITORY_URL}.git"},
        "homepage": REPOSITORY_URL,
        "documentation": f"{REPOSITORY_URL}/blob/main/Interpreter.Mcp/README.md",
        "support": f"{REPOSITORY_URL}/issues",
        "icon": "icon.png",
        "icons": [{"src": "icon.png", "size": f"{icon_size[0]}x{icon_size[1]}"}],
        "server": {
            "type": "binary",
            "entry_point": f"server/{exe_name}",
            "mcp_config": {
                "command": "${__dirname}/server/" + exe_name,
                "args": [],
                "env": {},
            },
        },
        "tools": tools,
        "tools_generated": False,
        "keywords": ["whitespace", "esolang", "mcp", "dotnet"],
        "license": "MIT",
        "compatibility": {"platforms": [platform]},
        "_meta": {
            "com.microsoft.windows": {
                "static_responses": {
                    "initialize": results["initialize"],
                    "tools/list": results["tools/list"],
                }
            }
        },
    }


def run_checked(command, **kwargs):
    print("+", " ".join(command), flush=True)
    result = subprocess.run(command, **kwargs)
    if result.returncode != 0:
        fail(f"command failed with {result.returncode}: {' '.join(command)}")
    return result


# STL program: push 'A' (65), output char, end.
RUN_SMOKE_CALL = (
    "tools/call",
    {
        "name": "whitespace_run",
        "arguments": {"source": "SSSTSSSSSTLTLSSLLL", "format": "stl"},
    },
)


def check_run_smoke(call):
    structured = call.get("structuredContent") or {}
    if structured.get("status") != "completed" or structured.get("outputText") != "A":
        fail(f"whitespace_run smoke call failed: {json.dumps(call)[:500]}")


def cmd_probe(args):
    # Include a whitespace_run call, not just initialize/tools/list, so
    # the probe exercises tool execution and structured-output
    # serialization on the probed platform (the Windows AOT binary,
    # which the Linux publish job cannot run).
    results = probe(args.exe, extra_requests=[RUN_SMOKE_CALL])
    check_server_identity(results, args.expect_version)
    check_run_smoke(results["_extra"][0])
    print(json.dumps(results, ensure_ascii=False, indent=2))
    return 0


def cmd_pack(args):
    tag = args.tag
    if not re.fullmatch(r"v[0-9][^/\s]*", tag):
        fail(f"release tag must look like v<version>, got: {tag}")
    version = tag[1:]

    # The pointer package ships Interpreter.Mcp/.mcp/server.json as-is,
    # so a tag cut with a stale server.json would stage a wrong-version
    # Registry entry to NuGet.org; fail before anything is published.
    with open(args.server_json, encoding="utf-8") as f:
        server = json.load(f)
    server_versions = [server.get("version")] + [
        package.get("version") for package in server.get("packages", [])
    ]
    if any(v != version for v in server_versions):
        fail(
            f"{args.server_json} versions {server_versions} do not match "
            f"release tag {tag}"
        )

    executables = {}
    for rid in RIDS:
        name = f"{TOOL}-{tag}-{rid}" + (".exe" if rid == "win-x64" else "")
        path = os.path.join(args.executables, name)
        if not os.path.isfile(path) or os.path.getsize(path) == 0:
            fail(f"standalone executable not found or empty: {path}")
        executables[rid] = path

    # Tool definitions and server identity are platform-independent, so
    # capture the static responses once from the host-RID executable and
    # embed them in every bundle.
    os.chmod(executables[HOST_RID], 0o755)
    results = probe(executables[HOST_RID])
    check_server_identity(results, version)

    os.makedirs(args.output, exist_ok=True)
    bundles = []
    with tempfile.TemporaryDirectory(prefix="mcpb-stage-") as staging_root:
        staged_icon = os.path.join(staging_root, "icon.png")
        stage_icon(args.icon, staged_icon)
        for rid in RIDS:
            _, exe_name = RIDS[rid]
            stage = os.path.join(staging_root, rid)
            os.makedirs(os.path.join(stage, "server"))
            dest_exe = os.path.join(stage, "server", exe_name)
            shutil.copyfile(executables[rid], dest_exe)
            os.chmod(dest_exe, 0o755)
            shutil.copyfile(staged_icon, os.path.join(stage, "icon.png"))
            shutil.copyfile(args.license, os.path.join(stage, "LICENSE"))
            manifest = build_manifest(
                rid, version, results, png_size(os.path.join(stage, "icon.png"))
            )
            manifest_path = os.path.join(stage, "manifest.json")
            with open(manifest_path, "w", encoding="utf-8") as f:
                json.dump(manifest, f, ensure_ascii=False, indent=2)
                f.write("\n")
            run_mcpb([args.mcpb, "validate", manifest_path])
            bundle = os.path.join(args.output, f"{TOOL}-{tag}-{rid}.mcpb")
            if os.path.exists(bundle):
                os.remove(bundle)
            run_mcpb([args.mcpb, "pack", stage, bundle])
            if not os.path.isfile(bundle) or os.path.getsize(bundle) == 0:
                fail(f"mcpb pack did not produce {bundle}")
            fix_executable_bit(bundle, f"server/{exe_name}")
            verify_bundle(bundle, exe_name)
            # fix_executable_bit rewrites the archive; confirm mcpb.cli
            # can still read the rewritten bundle.
            run_mcpb([args.mcpb, "info", bundle])
            bundles.append(bundle)

    if len(bundles) != len(RIDS):
        fail(f"expected {len(RIDS)} bundles, produced {len(bundles)}")

    smoke_test_bundle(
        os.path.join(args.output, f"{TOOL}-{tag}-{HOST_RID}.mcpb"), version
    )
    for bundle in bundles:
        print(f"{bundle} ({os.path.getsize(bundle)} bytes)")
    return 0


def run_mcpb(command):
    """Run the pinned mcpb.cli, which targets net8.0.

    Release/CI jobs install .NET 10/11 only, so roll forward to the
    installed major version instead of relying on every caller to set
    DOTNET_ROLL_FORWARD.
    """
    env = dict(os.environ, DOTNET_ROLL_FORWARD="LatestMajor")
    return run_checked(command, env=env)


def verify_bundle(bundle, exe_name):
    """Assert the bundle holds exactly the expected entries.

    The entry point must carry the Unix executable bit (all RIDs, not
    just the host one smoke-tested later), so a packaging change that
    adds, drops, or de-permissions a file fails the release.
    """
    expected = {"manifest.json", f"server/{exe_name}", "icon.png", "LICENSE"}
    with zipfile.ZipFile(bundle) as archive:
        names = archive.namelist()
        if set(names) != expected or len(names) != len(expected):
            fail(f"{bundle}: contents {sorted(names)} != expected {sorted(expected)}")
        entry_info = archive.getinfo(f"server/{exe_name}")
        if not (entry_info.external_attr >> 16) & 0o111:
            fail(f"entry point in {bundle} has no executable bit")


def fix_executable_bit(bundle, entry_point):
    """Set the Unix executable bit on the entry point inside the bundle.

    mcpb.cli 0.3.5 pack stores every file as 0644, which would leave
    the server binary non-executable after unpacking on Linux/macOS.
    Rewrite the zip with 0755 on the entry point; other entries are
    normalized to 0644 (directories 0755).
    """
    with zipfile.ZipFile(bundle) as archive:
        entries = [(info, archive.read(info.filename)) for info in archive.infolist()]
    if entry_point not in [info.filename for info, _ in entries]:
        fail(f"entry point {entry_point} missing from bundle {bundle}")
    fd, rewritten = tempfile.mkstemp(
        suffix=".mcpb", dir=os.path.dirname(os.path.abspath(bundle))
    )
    os.close(fd)
    try:
        with zipfile.ZipFile(rewritten, "w", zipfile.ZIP_DEFLATED) as archive:
            for info, data in entries:
                new_info = zipfile.ZipInfo(info.filename, info.date_time)
                new_info.compress_type = zipfile.ZIP_DEFLATED
                new_info.create_system = 3  # Unix
                if info.filename == entry_point:
                    new_info.external_attr = 0o100755 << 16
                elif info.is_dir():
                    new_info.external_attr = 0o040755 << 16
                else:
                    # Normalize rather than copying: a non-Unix source
                    # entry could carry external_attr 0, which would
                    # unpack as mode 0000.
                    new_info.external_attr = 0o100644 << 16
                archive.writestr(new_info, data)
        os.chmod(rewritten, 0o644)
        os.replace(rewritten, bundle)
    except BaseException:
        if os.path.exists(rewritten):
            os.remove(rewritten)
        raise


def smoke_test_bundle(bundle, version):
    """Unpack the host-RID bundle and verify it against its manifest."""
    with tempfile.TemporaryDirectory(prefix="mcpb-smoke-") as unpacked:
        with zipfile.ZipFile(bundle) as archive:
            entry_info = archive.getinfo(f"server/{TOOL}")
            if not (entry_info.external_attr >> 16) & 0o111:
                fail(f"entry point in {bundle} has no executable bit")
            archive.extractall(unpacked)
        with open(os.path.join(unpacked, "manifest.json"), encoding="utf-8") as f:
            manifest = json.load(f)
        exe = os.path.join(unpacked, *manifest["server"]["entry_point"].split("/"))
        if not os.path.isfile(exe):
            fail(f"bundle entry point missing after unpack: {exe}")
        os.chmod(exe, 0o755)
        actual = probe(exe, extra_requests=[RUN_SMOKE_CALL])
        check_server_identity(actual, version)
        static = manifest["_meta"]["com.microsoft.windows"]["static_responses"]
        for method in ("initialize", "tools/list"):
            if actual[method] != static[method]:
                fail(f"static {method} response does not match the actual result")
        check_run_smoke(actual["_extra"][0])
    print(f"smoke test passed: {bundle}")


def cmd_registry_server_json(args):
    assets = {}
    for spec in args.asset:
        parts = spec.split("=", 2)
        if len(parts) != 3:
            fail(f"--asset must be RID=URL=FILE, got: {spec}")
        rid, url, path = parts
        if rid not in RIDS:
            fail(f"unknown RID in --asset: {rid}")
        if rid in assets:
            fail(f"duplicate --asset for RID: {rid}")
        assets[rid] = (url, path)
    missing = [rid for rid in RIDS if rid not in assets]
    if missing:
        fail(f"missing .mcpb assets for RIDs: {', '.join(missing)}")

    with open(args.server_json, encoding="utf-8") as f:
        server = json.load(f)
    if server.get("version") != args.version:
        fail(
            f"server.json version is {server.get('version')!r}, "
            f"expected {args.version!r}"
        )

    packages = server.get("packages", [])
    if any(package.get("registryType") == "mcpb" for package in packages):
        fail(f"{args.server_json} already contains mcpb packages")
    if not any(package.get("registryType") == "nuget" for package in packages):
        fail(f"{args.server_json} has no nuget package to submit alongside")
    for rid in RIDS:
        url, path = assets[rid]
        if not os.path.isfile(path) or os.path.getsize(path) == 0:
            fail(f".mcpb asset for {rid} not found or empty: {path}")
        if not url.startswith("https://"):
            fail(f".mcpb asset URL for {rid} is not https: {url}")
        # Attestation verification (in publish-mcp.yml) proves the file
        # was built by release.yml, but not that it is this version's
        # bundle for this RID; bind the manifest before hashing it into
        # the Registry submission.
        platform, exe_name = RIDS[rid]
        try:
            with zipfile.ZipFile(path) as archive:
                manifest = json.loads(archive.read("manifest.json"))
        except Exception as error:
            fail(f".mcpb asset for {rid} has no readable manifest.json: {error}")
        if manifest.get("name") != TOOL or manifest.get("version") != args.version:
            fail(
                f".mcpb asset for {rid} manifest is "
                f"{manifest.get('name')!r} {manifest.get('version')!r}, "
                f"expected {TOOL!r} {args.version!r}"
            )
        if manifest.get("compatibility", {}).get("platforms") != [platform]:
            fail(f".mcpb asset for {rid} manifest platforms != [{platform!r}]")
        if manifest.get("server", {}).get("entry_point") != f"server/{exe_name}":
            fail(f".mcpb asset for {rid} manifest entry_point mismatch")
        digest = hashlib.sha256()
        with open(path, "rb") as f:
            for chunk in iter(lambda: f.read(1024 * 1024), b""):
                digest.update(chunk)
        server.setdefault("packages", []).append(
            {
                "registryType": "mcpb",
                "identifier": url,
                "fileSha256": digest.hexdigest(),
                "version": args.version,
                "transport": {"type": "stdio"},
            }
        )

    os.makedirs(os.path.dirname(os.path.abspath(args.output)), exist_ok=True)
    with open(args.output, "w", encoding="utf-8") as f:
        json.dump(server, f, ensure_ascii=False, indent=2)
        f.write("\n")
    print(f"wrote {args.output} with {len(RIDS)} mcpb packages")
    return 0


def cmd_install_mcpb(args):
    """Download, hash-verify, and install the pinned mcpb.cli tool."""
    dest = os.path.abspath(args.dest)
    if os.path.isdir(dest):
        shutil.rmtree(dest)
    with tempfile.TemporaryDirectory(prefix="mcpb-cli-") as src:
        package = os.path.join(src, f"mcpb.cli.{MCPB_CLI_VERSION}.nupkg")
        url = (
            "https://api.nuget.org/v3-flatcontainer/mcpb.cli/"
            f"{MCPB_CLI_VERSION}/mcpb.cli.{MCPB_CLI_VERSION}.nupkg"
        )
        print(f"downloading {url}", flush=True)
        for attempt in range(1, 4):
            try:
                with urllib.request.urlopen(url, timeout=60) as response:
                    # read() raises IncompleteRead on a truncated body;
                    # copyfileobj would silently write a partial package
                    # (caught later by the hash check, but not retried).
                    data = response.read()
                    length = response.headers.get("Content-Length")
                    if length is not None and len(data) != int(length):
                        raise OSError(
                            f"truncated download: {len(data)} of {length} bytes"
                        )
                with open(package, "wb") as f:
                    f.write(data)
                break
            except (OSError, http.client.HTTPException) as error:
                if attempt == 3:
                    raise
                print(f"download attempt {attempt} failed ({error}); retrying")
                time.sleep(5 * attempt)
        with open(package, "rb") as f:
            digest = base64.b64encode(hashlib.sha512(f.read()).digest()).decode()
        if digest != MCPB_CLI_SHA512:
            fail(f"mcpb.cli {MCPB_CLI_VERSION} package hash mismatch: {digest}")
        print("mcpb.cli package hash verified", flush=True)
        config = os.path.join(src, "nuget.config")
        with open(config, "w", encoding="utf-8") as f:
            f.write(
                '<?xml version="1.0" encoding="utf-8"?>\n'
                "<configuration><packageSources><clear />"
                f'<add key="local" value="{src}" />'
                "</packageSources></configuration>\n"
            )
        run_checked(
            [
                "dotnet",
                "tool",
                "install",
                "mcpb.cli",
                "--version",
                MCPB_CLI_VERSION,
                "--tool-path",
                dest,
                "--configfile",
                config,
            ]
        )
    print(os.path.join(dest, "mcpb"))
    return 0


def main():
    # Probe output contains non-ASCII tool descriptions; keep stdout
    # UTF-8 even under a legacy Windows code page.
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    subparsers = parser.add_subparsers(dest="command", required=True)

    probe_parser = subparsers.add_parser("probe", help="probe an MCP executable")
    probe_parser.add_argument("exe")
    probe_parser.add_argument(
        "--expect-version",
        help="also require serverInfo.version to equal this version",
    )
    probe_parser.set_defaults(func=cmd_probe)

    pack_parser = subparsers.add_parser("pack", help="stage and pack .mcpb bundles")
    pack_parser.add_argument("--tag", required=True)
    pack_parser.add_argument("--executables", required=True)
    pack_parser.add_argument("--output", required=True)
    pack_parser.add_argument("--mcpb", required=True, help="path to the mcpb CLI")
    pack_parser.add_argument(
        "--server-json", default="Interpreter.Mcp/.mcp/server.json"
    )
    pack_parser.add_argument("--icon", default="icon.png")
    pack_parser.add_argument("--license", default="LICENSE")
    pack_parser.set_defaults(func=cmd_pack)

    registry_parser = subparsers.add_parser(
        "registry-server-json", help="inject mcpb packages into server.json"
    )
    registry_parser.add_argument("--server-json", required=True)
    registry_parser.add_argument("--output", required=True)
    registry_parser.add_argument("--version", required=True)
    registry_parser.add_argument("--asset", action="append", required=True)
    registry_parser.set_defaults(func=cmd_registry_server_json)

    install_parser = subparsers.add_parser(
        "install-mcpb", help="install the pinned, hash-verified mcpb.cli"
    )
    install_parser.add_argument("--dest", required=True)
    install_parser.set_defaults(func=cmd_install_mcpb)

    args = parser.parse_args()
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
