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
    parser.add_argument("--lighting", action="store_true", help="Include time-of-day and fast-cycle stress cases")
    parser.add_argument("--captures", type=pathlib.Path, help="Save a rendered PNG after each timed case")
    args = parser.parse_args()
    app = args.app.resolve()
    report = args.report.resolve()
    if report.exists() or pathlib.Path(str(report) + '.ready').exists():
        parser.error('Choose a fresh report path; existing measurements are preserved.')
    if args.captures:
        args.captures = args.captures.resolve()
        if args.captures.exists() and any(args.captures.iterdir()):
            parser.error('Choose an empty or new captures directory to preserve previous reviews.')
    report.parent.mkdir(parents=True, exist_ok=True)
    with (app / 'Contents/Info.plist').open('rb') as stream:
        executable = plistlib.load(stream)['CFBundleExecutable']
    log = pathlib.Path(str(report) + '.log')
    ready = pathlib.Path(str(report) + '.ready')
    start = time.perf_counter()
    process = subprocess.Popen([
        str(app / 'Contents/MacOS' / executable), '--descent-report', str(report),
        *(['--descent-lighting'] if args.lighting else []),
        *(['--descent-captures', str(args.captures)] if args.captures else []),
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
        if args.lighting and (not result.get('realtimeReflectionsEnabled') or result.get('renderedReflectionProbes', 0) < 2):
            raise RuntimeError('Lighting benchmark must render both real-time reflection probes.')
        if args.lighting:
            nearby = [case for case in result['cases'] if case.get('nearAirport')]
            if len(nearby) != 20 or any(not 100 <= case.get('simulationTimeAtEnd', 0) <= 115 for case in nearby):
                raise RuntimeError('Near-airport cases must sample the moving approach around t=110 s, before touchdown.')
        for case in result['cases']:
            if case.get('overlayOpen'):
                raise RuntimeError('An unexpected menu or panel interrupted the automated case.')
            if args.captures:
                capture = case.get('captureFile')
                if not capture or not (args.captures / capture).is_file():
                    raise RuntimeError('Missing rendered case capture: ' + case['scenario'] + ' / ' + case['camera'])
                if case.get('captureCyanPixels', 0) >= 100 or case.get('captureMagentaPixels', 0) >= 100:
                    raise RuntimeError('Missing or uncompiled shader in case capture: ' + capture)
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
