#!/usr/bin/env python3
"""Run the explicitly built macOS benchmark and record process-to-first-frame latency."""
import argparse
import json
import pathlib
import plistlib
import subprocess
import time


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('app', type=pathlib.Path)
    parser.add_argument('report', type=pathlib.Path)
    args = parser.parse_args()
    app = args.app.resolve()
    report = args.report.resolve()
    if report.exists() or pathlib.Path(str(report) + '.ready').exists():
        parser.error('Choose a fresh report path; existing measurements are preserved.')
    report.parent.mkdir(parents=True, exist_ok=True)
    with (app / 'Contents/Info.plist').open('rb') as stream:
        executable = plistlib.load(stream)['CFBundleExecutable']
    log = pathlib.Path(str(report) + '.log')
    ready = pathlib.Path(str(report) + '.ready')
    start = time.perf_counter()
    process = subprocess.Popen([
        str(app / 'Contents/MacOS' / executable), '--descent-report', str(report),
        '-screen-width', '1280', '-screen-height', '720', '-screen-fullscreen', '0', '-logFile', str(log)
    ], stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)
    first_frame = None
    offset = 0
    try:
        while process.poll() is None:
            if first_frame is None and ready.exists():
                first_frame = time.perf_counter() - start
                print(f'First rendered frame after process launch: {first_frame:.3f} s', flush=True)
            if log.exists():
                with log.open(errors='replace') as stream:
                    stream.seek(offset)
                    for line in stream:
                        if line.startswith('BENCHMARK ') or line.startswith('DESCENT_BENCHMARK_COMPLETE'):
                            print(line.rstrip(), flush=True)
                    offset = stream.tell()
            if time.perf_counter() - start > 600:
                raise TimeoutError('Benchmark exceeded ten minutes; inspect ' + str(log))
            time.sleep(.05)
        if process.returncode != 0 or not report.exists():
            raise RuntimeError(f'Benchmark failed (exit {process.returncode}); inspect {log}')
        result = json.loads(report.read_text())
        for case in result['cases']:
            if 'renderedFrames' in case and abs(case['frames'] - case['renderedFrames']) > 1:
                raise RuntimeError('Frame samples do not match rendered frames: ' + case['scenario'] + ' / ' + case['camera'])
        result['launchToFirstRenderedFrameSeconds'] = first_frame
        result['launchMeasurementPollingIntervalSeconds'] = .05
        report.write_text(json.dumps(result, indent=2, ensure_ascii=False) + '\n')
        print(f"Completed {len(result['cases'])} cases: {report}", flush=True)
    finally:
        if process.poll() is None:
            process.terminate()
            process.wait(timeout=10)


if __name__ == '__main__':
    main()
