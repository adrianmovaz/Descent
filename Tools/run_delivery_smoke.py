#!/usr/bin/env python3
"""Exercise the actual macOS delivery app and preserve its report and screenshots."""
import argparse
import json
import pathlib
import plistlib
import subprocess
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("app", type=pathlib.Path)
    parser.add_argument("report", type=pathlib.Path)
    args = parser.parse_args()
    report = args.report.resolve()
    ready = pathlib.Path(str(report) + ".ready")
    if report.exists() or ready.exists() or list(report.parent.glob(report.stem + "-*.png")):
        parser.error("Use a fresh report name to preserve prior acceptance evidence.")
    report.parent.mkdir(parents=True, exist_ok=True)
    with (args.app / "Contents/Info.plist").open("rb") as stream:
        executable = plistlib.load(stream)["CFBundleExecutable"]
    start = time.perf_counter()
    process = subprocess.Popen([
        str(args.app.resolve() / "Contents/MacOS" / executable),
        "--descent-smoke-report", str(report), "-screen-width", "1280", "-screen-height", "720",
        "-screen-fullscreen", "0", "-logFile", str(report.with_suffix(".log"))
    ], stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
    first_frame = None
    try:
        while process.poll() is None:
            if first_frame is None and ready.exists():
                first_frame = time.perf_counter() - start
            if time.perf_counter() - start > 180:
                raise TimeoutError("Delivery acceptance check exceeded three minutes.")
            time.sleep(.05)
        code = process.returncode
    finally:
        if process.poll() is None:
            process.terminate()
            process.wait(timeout=10)
    if not report.is_file():
        raise RuntimeError("Player did not produce its acceptance report; inspect the log.")
    data = json.loads(report.read_text())
    if code != 0 or not data.get("passed"):
        raise RuntimeError(data.get("error") or f"Player exited with {code}")
    if first_frame is None or first_frame > 10 or data["firstRenderedFrameEngineSeconds"] >= 5:
        raise RuntimeError("Initial load exceeds the RF-01/RNF-02 acceptance budget.")
    if len(data.get("captures", [])) != 21:
        raise RuntimeError("Expected 21 delivery captures.")
    for capture in data["captures"]:
        if not (report.parent / capture).is_file():
            raise RuntimeError("Missing capture: " + capture)
    data["processDurationSeconds"] = time.perf_counter() - start
    data["launchToFirstRenderedFrameSeconds"] = first_frame
    data["launchMeasurementPollingIntervalSeconds"] = .05
    report.write_text(json.dumps(data, indent=2, ensure_ascii=False) + "\n")
    print(f"Passed {len(data['checks'])} checks with {len(data['captures'])} captures: {report}")


if __name__ == "__main__":
    main()
