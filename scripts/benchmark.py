#!/usr/bin/env python3
"""Measure local P2P downloads and compare them with a ranged HTTP origin."""
import argparse
import csv
import os
from pathlib import Path
import re
import socket
import struct
import subprocess
import tempfile
import threading
import time
from concurrent.futures import ThreadPoolExecutor
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from urllib.error import URLError
from urllib.request import Request, urlopen

ROOT = Path(__file__).resolve().parents[1]
TRACKER_DLL = ROOT / "src/Tracker/bin/Debug/net8.0/Tracker.dll"
PEER_DLL = ROOT / "src/Peer/bin/Debug/net8.0/Peer.dll"
CHUNK_SIZE = 524288
REQUEST_LINE = re.compile(r"Request finished HTTP")
REROUTE_LINE = re.compile(r"Rerouted .* in (\d+) ms")


def free_port():
    with socket.socket() as sock:
        sock.bind(("127.0.0.1", 0))
        return sock.getsockname()[1]


def read_lines(process, lines):
    for line in process.stdout:
        lines.append(line.rstrip())


def start_process(args, cwd, env, lines=None):
    process = subprocess.Popen(args, cwd=cwd, env=env, stdout=subprocess.PIPE,
                               stderr=subprocess.STDOUT, text=True, bufsize=1)
    if lines is not None:
        threading.Thread(target=read_lines, args=(process, lines), daemon=True).start()
    return process


def stop(process):
    if process is None or process.poll() is not None:
        return
    process.terminate()
    try:
        process.wait(timeout=3)
    except subprocess.TimeoutExpired:
        process.kill()
        process.wait(timeout=3)


def http_ready(url, timeout=45):
    deadline = time.monotonic() + timeout
    while time.monotonic() < deadline:
        try:
            with urlopen(url, timeout=1):
                return
        except (OSError, URLError):
            time.sleep(.1)
    raise RuntimeError(f"Service did not become ready: {url}")


def encode_7bit(value):
    result = bytearray()
    while value >= 0x80:
        result.append((value & 0x7f) | 0x80)
        value >>= 7
    result.append(value)
    return bytes(result)


def fetch_peer_chunk(address, media_id, index):
    host, port = address.rsplit(":", 1)
    encoded = media_id.encode("utf-8")
    request = bytes([1]) + encode_7bit(len(encoded)) + encoded + struct.pack("<i", index)
    started = time.perf_counter()
    with socket.create_connection((host, int(port)), timeout=3) as conn:
        conn.sendall(request)
        response = conn.recv(1)
        while len(response) < 1:
            response += conn.recv(1)
        if response[0] != 2:
            raise RuntimeError(f"Peer returned protocol type {response[0]}")
        length_bytes = bytearray()
        while len(length_bytes) < 4:
            length_bytes.extend(conn.recv(4 - len(length_bytes)))
        length = struct.unpack("<i", length_bytes)[0]
        data = bytearray()
        while len(data) < length:
            data.extend(conn.recv(length - len(data)))
    return (time.perf_counter() - started) * 1000, len(data)


def count_chunks(directory, media_id, expected):
    folder = Path(directory) / media_id
    return len(list(folder.glob("*.chunk"))) >= expected


def p2p_run(leechers, file_path, root, dropout=False):
    root.mkdir(parents=True, exist_ok=True)
    tracker_port = free_port()
    tracker_url = f"http://127.0.0.1:{tracker_port}"
    tracker_lines = []
    tracker_env = os.environ.copy()
    tracker_env["DOTNET_ROLL_FORWARD"] = "Major"
    tracker_env["ConnectionStrings__Default"] = f"Data Source={root}/tracker.db"
    tracker_env["Logging__LogLevel__Microsoft.AspNetCore"] = "Information"
    tracker = start_process(["dotnet", str(TRACKER_DLL), "--urls", tracker_url], ROOT / "src/Tracker", tracker_env, tracker_lines)
    peer_processes = []
    peer_logs = []
    try:
        started = time.perf_counter()
        http_ready(f"{tracker_url}/api/peers")
        startup_ms = (time.perf_counter() - started) * 1000
        media_id = "benchmark"
        seed_count = 2 if dropout else 1
        seed_ports = [free_port() for _ in range(seed_count)]
        for index, port in enumerate(seed_ports):
            lines = []
            args = ["dotnet", str(PEER_DLL), f"--Tracker:Url={tracker_url}",
                    f"--Peer:Id=seed-{index}", f"--Peer:Port={port}",
                    f"--Peer:StreamPort={free_port()}", f"--Peer:DataDir={root}/seed-{index}",
                    f"--Peer:Seed:0:Id={media_id}", f"--Peer:Seed:0:File={file_path}"]
            peer_processes.append(start_process(args, ROOT / "src/Peer", tracker_env, lines))
            peer_logs.append(lines)
        manifest_url = f"{tracker_url}/api/media/{media_id}/manifest"
        http_ready(f"{tracker_url}/api/peers")
        deadline = time.monotonic() + 30
        while time.monotonic() < deadline:
            try:
                with urlopen(manifest_url, timeout=1) as response:
                    manifest = __import__("json").load(response)
                break
            except (OSError, URLError):
                time.sleep(.05)
        else:
            raise RuntimeError("Seeder did not publish its manifest")
        total_chunks = manifest["chunkCount"]

        clients = []
        download_started = time.perf_counter()
        for index in range(leechers):
            port = free_port()
            data_dir = f"{root}/leecher-{index}"
            lines = []
            args = ["dotnet", str(PEER_DLL), f"--Tracker:Url={tracker_url}",
                    f"--Peer:Id=leecher-{index}", f"--Peer:Port={port}",
                    f"--Peer:StreamPort={free_port()}", f"--Peer:DataDir={data_dir}",
                    f"--Peer:Download:0={media_id}"]
            clients.append((data_dir, lines))
            peer_processes.append(start_process(args, ROOT / "src/Peer", tracker_env, lines))
            peer_logs.append(lines)

        dropout_ms = None
        if dropout:
            first_client_log = clients[0][1]
            deadline = time.monotonic() + 30
            while time.monotonic() < deadline and not any("Verified chunk" in line for line in first_client_log):
                time.sleep(.002)
            if not any("Verified chunk" in line for line in first_client_log):
                raise RuntimeError("Dropout client did not start transferring")
            stop(peer_processes[0])

        deadline = time.monotonic() + 120
        while time.monotonic() < deadline and not all(count_chunks(path, media_id, total_chunks) for path, _ in clients):
            time.sleep(.01)
        if not all(count_chunks(path, media_id, total_chunks) for path, _ in clients):
            raise RuntimeError(f"P2P download timed out for {leechers} leecher(s)")
        download_ms = (time.perf_counter() - download_started) * 1000

        chunk_times = []
        for index in range(total_chunks):
            elapsed, _ = fetch_peer_chunk(f"127.0.0.1:{seed_ports[-1]}", media_id, index)
            chunk_times.append(elapsed)
        if dropout:
            reroutes = [int(match.group(1)) for lines in peer_logs for line in lines
                        if (match := REROUTE_LINE.search(line))]
            dropout_ms = reroutes[0] if reroutes else None

        tracker_requests = sum(1 for line in tracker_lines if REQUEST_LINE.search(line))
        source_bytes = 0
        for line in (line for logs in peer_logs for line in logs):
            match = re.search(r"Verified chunk (\d+)/\d+ for .* from seed-", line)
            if match:
                index = int(match.group(1))
                source_bytes += min(CHUNK_SIZE, Path(file_path).stat().st_size - index * CHUNK_SIZE)
        return {"leechers": leechers, "startup_ms": startup_ms,
                "avg_chunk_latency_ms": sum(chunk_times) / max(1, len(chunk_times)),
                "download_total_ms": download_ms, "tracker_requests": tracker_requests,
                "seeder_origin_bytes": source_bytes, "dropout_reroute_ms": dropout_ms}
    finally:
        for process in peer_processes:
            stop(process)
        stop(tracker)


def baseline_run(leechers, file_path):
    file_bytes = Path(file_path).read_bytes()
    hits = {"requests": 0, "bytes": 0, "latencies": [], "lock": threading.Lock()}

    class Handler(BaseHTTPRequestHandler):
        def do_GET(self):
            match = re.fullmatch(r"/benchmark/(\d+)", self.path)
            if not match:
                self.send_error(404)
                return
            index = int(match.group(1))
            start = index * CHUNK_SIZE
            payload = file_bytes[start:start + CHUNK_SIZE]
            self.send_response(206)
            self.send_header("Content-Length", str(len(payload)))
            self.send_header("Content-Range", f"bytes {start}-{start + len(payload) - 1}/{len(file_bytes)}")
            self.end_headers()
            self.wfile.write(payload)
            with hits["lock"]:
                hits["requests"] += 1
                hits["bytes"] += len(payload)

        def log_message(self, *_):
            pass

    server = ThreadingHTTPServer(("127.0.0.1", 0), Handler)
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    total_chunks = (len(file_bytes) + CHUNK_SIZE - 1) // CHUNK_SIZE

    def download_one():
        for index in range(total_chunks):
            started = time.perf_counter()
            with urlopen(Request(f"http://127.0.0.1:{server.server_port}/benchmark/{index}",
                                 headers={"Range": f"bytes={index * CHUNK_SIZE}-{min(len(file_bytes) - 1, (index + 1) * CHUNK_SIZE - 1)}"})) as response:
                response.read()
            with hits["lock"]:
                hits["latencies"].append((time.perf_counter() - started) * 1000)

    try:
        started = time.perf_counter()
        with ThreadPoolExecutor(max_workers=leechers) as pool:
            list(pool.map(lambda _: download_one(), range(leechers)))
        elapsed = (time.perf_counter() - started) * 1000
        return {"baseline_requests": hits["requests"], "baseline_bytes": hits["bytes"],
                "baseline_total_ms": elapsed,
                "baseline_avg_chunk_latency_ms": sum(hits["latencies"]) / max(1, len(hits["latencies"]))}
    finally:
        server.shutdown()
        server.server_close()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", default=str(ROOT / "docs" / "benchmarks.csv"))
    args = parser.parse_args()
    if not TRACKER_DLL.exists() or not PEER_DLL.exists():
        raise SystemExit("Build the solution first: DOTNET_ROLL_FORWARD=Major dotnet build P2PStream.slnx")
    results = []
    with tempfile.TemporaryDirectory(prefix="stremix-bench-") as temp:
        root = Path(temp)
        media = root / "bench.bin"
        media.write_bytes(os.urandom(CHUNK_SIZE * 20 + 731))
        for leechers in (1, 3, 5):
            case = p2p_run(leechers, media, root / f"n{leechers}")
            case.update(baseline_run(leechers, media))
            results.append(case)
        dropout_file = root / "dropout.bin"
        dropout_file.write_bytes(os.urandom(CHUNK_SIZE * 120 + 311))
        dropout = p2p_run(1, dropout_file, root / "dropout", dropout=True)
        dropout["case"] = "dropout"
        results.append(dropout)

    output = Path(args.output)
    output.parent.mkdir(parents=True, exist_ok=True)
    fields = ["case", "leechers", "startup_ms", "avg_chunk_latency_ms", "download_total_ms",
              "tracker_requests", "seeder_origin_bytes", "baseline_requests", "baseline_bytes",
              "baseline_total_ms", "baseline_avg_chunk_latency_ms", "dropout_reroute_ms"]
    with output.open("w", newline="", encoding="utf-8") as f:
        writer = csv.DictWriter(f, fieldnames=fields)
        writer.writeheader()
        for row in results:
            writer.writerow({field: row.get(field, "") for field in fields})
    markdown = output.with_suffix(".md")
    lines = ["# Measured local benchmark", "", "One seeded peer served 20 chunks to N concurrent leechers. The dropout run used 120 chunks and two seeders; one was stopped after transfer began. HTTP baseline requests used the same file and Range-sized payloads.", "",
             "| Case | Startup ms | Avg P2P chunk ms | P2P total ms | Tracker requests | Seeder bytes | HTTP requests | HTTP bytes | HTTP total ms | Dropout reroute ms |",
             "|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|"]
    for row in results:
        label = f"N={row['leechers']}" if "case" not in row else row["case"]
        lines.append("| " + " | ".join([label] + [str(row.get(key, "—")) for key in
            ("startup_ms", "avg_chunk_latency_ms", "download_total_ms", "tracker_requests",
             "seeder_origin_bytes", "baseline_requests", "baseline_bytes", "baseline_total_ms", "dropout_reroute_ms")]) + " |")
    markdown.write_text("\n".join(lines) + "\n", encoding="utf-8")
    print(f"Wrote measured CSV to {output} and table to {markdown}")
    print("\n".join(lines))


if __name__ == "__main__":
    main()
