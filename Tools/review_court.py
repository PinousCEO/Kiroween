"""Replay the packaged game on a private Windows desktop with software D3D11."""
import argparse
import ctypes
from ctypes import wintypes
from datetime import datetime, timezone
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile
import time
import uuid

GIB = 1024 ** 3
ROOT = Path(__file__).resolve().parents[1]


def run_player(exe, log, scratch, player_flags, evidence, width):
    import win32api
    import win32con
    import win32event
    import win32job
    import win32process

    def available():
        return win32api.GlobalMemoryStatusEx()["AvailPhys"]

    if available() < 5 * GIB:
        raise RuntimeError("Less than 5 GiB available. Retry when the PC is idle.")
    name = "KiroweenCourt" + uuid.uuid4().hex
    user = ctypes.WinDLL("user32", use_last_error=True)
    user.CreateDesktopW.argtypes = [wintypes.LPCWSTR, wintypes.LPCWSTR, ctypes.c_void_p,
                                    wintypes.DWORD, wintypes.DWORD, ctypes.c_void_p]
    user.CreateDesktopW.restype = wintypes.HANDLE
    user.CloseDesktop.argtypes = [wintypes.HANDLE]
    job = win32job.CreateJobObject(None, name)
    desktop = user.CreateDesktopW(name, None, None, 0, 0x000F01FF, None)
    if not desktop:
        job.Close()
        raise ctypes.WinError(ctypes.get_last_error())
    process = None
    try:
        config = win32job.QueryInformationJobObject(job, win32job.JobObjectExtendedLimitInformation)
        flags = (win32job.JOB_OBJECT_LIMIT_JOB_MEMORY | win32job.JOB_OBJECT_LIMIT_PRIORITY_CLASS |
                 win32job.JOB_OBJECT_LIMIT_AFFINITY | win32job.JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE)
        mask, _ = win32process.GetProcessAffinityMask(win32api.GetCurrentProcess())
        config["BasicLimitInformation"].update(LimitFlags=flags, Affinity=1 << (mask.bit_length() - 1),
                                              PriorityClass=win32process.IDLE_PRIORITY_CLASS)
        config["JobMemoryLimit"] = min(int(5.8 * GIB), available() - int(.8 * GIB))
        win32job.SetInformationJobObject(job, win32job.JobObjectExtendedLimitInformation, config)
        # JOBOBJECT_CPU_RATE_CONTROL_INFORMATION uses hundredths of a percent.
        rate = (wintypes.DWORD * 2)(1 | 4, 550)
        kernel = ctypes.WinDLL("kernel32", use_last_error=True)
        set_limit = kernel.SetInformationJobObject
        set_limit.argtypes = [wintypes.HANDLE, ctypes.c_int, ctypes.c_void_p, wintypes.DWORD]
        if not set_limit(int(job), 15, ctypes.byref(rate), ctypes.sizeof(rate)):
            raise ctypes.WinError(ctypes.get_last_error())
        si = win32process.STARTUPINFO()
        si.dwFlags = win32con.STARTF_USESHOWWINDOW
        si.wShowWindow = win32con.SW_HIDE
        si.lpDesktop = "winsta0\\" + name
        args = [str(exe), "-batchmode", "-force-d3d11", "-force-driver-type-warp", "-screen-fullscreen", "0",
                "-screen-width", str(width), "-screen-height", str(width * 9 // 16), "-job-worker-count", "1",
                "-gate-rogue-test", *player_flags, "-logFile", str(log)]
        creation = (win32process.CREATE_SUSPENDED | win32process.CREATE_NO_WINDOW |
                    win32process.IDLE_PRIORITY_CLASS)
        env = dict(os.environ, TEMP=str(scratch), TMP=str(scratch), OMP_NUM_THREADS="1", DOTNET_PROCESSOR_COUNT="1")
        process, thread, _, _ = win32process.CreateProcess(str(exe), subprocess.list2cmdline(args), None, None,
                                                          False, creation, env, str(exe.parent), si)
        try:
            win32job.AssignProcessToJobObject(job, process)
        except BaseException:
            win32process.TerminateProcess(process, 1)
            raise
        win32process.ResumeThread(thread)
        started = time.monotonic()
        shutdown_seen = None
        while win32event.WaitForSingleObject(process, 1000) == win32con.WAIT_TIMEOUT:
            if available() < int(2.6 * GIB):
                raise RuntimeError("Available RAM fell below 2.6 GiB. Stopped this review.")
            if time.monotonic() - started > 1800:
                raise RuntimeError("The run exceeded 30 minutes. Inspect the saved player log.")
            if log.exists():
                text = log.read_text(encoding="utf-8-sig", errors="replace")
                match = re.search(r"Renderer:\s*(.+)", text)
                if match and not re.search(r"basic render|warp", match[1], re.I):
                    raise RuntimeError("The requested software renderer is unavailable.")
                if (evidence / "FAILED.txt").exists():
                    raise RuntimeError("A gameplay assertion failed. See FAILED.txt.")
                # Unity 6 can leave its invisible player resident after the verified
                # run has exited input and physics. Only release this private job.
                if (evidence / "PASSED.txt").is_file() and "Input System module state changed to: Shutdown." in text:
                    if shutdown_seen is None:
                        shutdown_seen = time.monotonic()
                    elif time.monotonic() - shutdown_seen > 8:
                        win32job.TerminateJobObject(job, 0)
                        win32event.WaitForSingleObject(process, 10000)
                        break
        return win32process.GetExitCodeProcess(process)
    finally:
        if process is not None and win32event.WaitForSingleObject(process, 0) == win32con.WAIT_TIMEOUT:
            win32job.TerminateJobObject(job, 1)
            win32event.WaitForSingleObject(process, 10000)
        job.Close()
        user.CloseDesktop(desktop)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--player", type=Path, default=ROOT / "Builds/Windows",
                        help="Folder containing the built BlackGate.exe")
    parser.add_argument("--out", type=Path, help="Parent folder for reviews on the same volume as the player")
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--title", action="store_true", help="Play the title and first card; capture both sides of the opening portal")
    mode.add_argument("--portal-film", action="store_true", help="Also record the opening on both sides at 24 frames per second")
    mode.add_argument("--boss-film", action="store_true", help="Record matched monitor and room frames of the boss swipe")
    parser.add_argument("--width", type=int, choices=(640, 960), default=640, help="Width of the software-rendered motion frames")
    args = parser.parse_args()
    if os.name != "nt":
        parser.error("This review uses Windows D3D11 WARP.")
    try:
        import win32job  # noqa: F401
    except ImportError:
        parser.error("This Python installation needs pywin32 (python -m pip install pywin32).")
    source = args.player.resolve()
    if not (source / "BlackGate.exe").is_file():
        parser.error(f"Missing player in {source}")
    base = (args.out or Path(tempfile.gettempdir()) / "KiroweenReviews").resolve()
    if base.drive.lower() != source.drive.lower() or base.is_relative_to(source):
        parser.error("Choose --out on the player's volume, outside the player folder.")
    base.mkdir(parents=True, exist_ok=True)
    stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ-")
    review = Path(tempfile.mkdtemp(prefix=stamp, dir=base))
    log = review / "QA/player.log"
    log.parent.mkdir()
    frames = review / "Frames"
    frames.mkdir()
    print(f"Review evidence: {review}", flush=True)
    # The executable derives its evidence and save roots from Application.dataPath.
    # Hard links isolate those roots without copying gigabytes or touching a player's save.
    stage = review / "Builds/Windows"
    stage.mkdir(parents=True)
    try:
        for folder, dirs, files in os.walk(source):
            dirs[:] = [d for d in dirs if d not in ("UserData", "QA") and not d.endswith("_DoNotShip")]
            target = stage / Path(folder).relative_to(source)
            target.mkdir(exist_ok=True)
            for filename in files:
                os.link(Path(folder) / filename, target / filename)
        if args.boss_film:
            flags = ["-gate-king", "-gate-film", "-gate-panel-film"]
            folder, stamp, still = "KingBurstOblique", "ROGUE KING OBLIQUE PASSED", "contact-room.jpg"
        elif args.title or args.portal_film:
            flags = ["-gate-title-review", "-gate-portal-review"]
            if args.portal_film:
                flags.append("-gate-portal-film")
            folder, stamp, still = "CourtEntrance", "ROGUE COURT ENTRANCE PASSED", "title-ready.jpg"
        else:
            flags = ["-gate-court-review"]
            folder, stamp, still = "RogueRun", "ROGUE REHEARSAL PASSED", "court-neutral.jpg"
        evidence = log.parent / folder
        result = run_player(stage / "BlackGate.exe", log, frames, flags, evidence, args.width)
        report = log.read_text(encoding="utf-8-sig", errors="replace") if log.is_file() else ""
        if (result or not re.search(r"Renderer:.*(Basic Render|WARP)", report, re.I)
                or stamp not in report or not (evidence / "PASSED.txt").is_file()
                or not (evidence / still).is_file()):
            raise RuntimeError(f"Native review did not pass. See {log}")
        print(f"Passed. Stills: {evidence}")
        if args.boss_film:
            monitor = sorted(p.name for p in (evidence / "monitor-frames").glob("*.jpg"))
            room = sorted(p.name for p in (evidence / "frames").glob("*.jpg"))
            declared = int((evidence / "frames.txt").read_text(encoding="utf-8-sig"))
            if len(monitor) != declared or room != monitor:
                raise RuntimeError("The monitor and room film have different frame inventories.")
            print(f"Matched film: {evidence / 'monitor-frames'} and {evidence / 'frames'}")
        elif args.title or args.portal_film:
            for timecode in ("010", "090", "155", "210", "265", "318", "380", "416", "465", "530", "645"):
                for side in ("monitor", "room"):
                    frame = evidence / f"portal-{timecode}-{side}.png"
                    if not frame.is_file() or not frame.stat().st_size:
                        raise RuntimeError(f"Missing portal capture: {frame}")
            measurements = (evidence / "landed-visitors.txt").read_text(encoding="utf-8-sig").splitlines()
            if len(measurements) != 4:
                raise RuntimeError("Missing post-crossing visitor controls.")
            for measurement in measurements:
                visitor = measurement.split()[0]
                for control in ("monitor", "without-body", "without-eyes", "room", "room-without-body"):
                    frame = evidence / f"{visitor}-{control}.png"
                    if not frame.is_file() or not frame.stat().st_size:
                        raise RuntimeError(f"Missing post-crossing render control: {frame}")
            print(f"11 paired camera stills and 4 measured visitor poses: {evidence}")
            if args.portal_film:
                film = evidence / "film"
                fps, count = map(int, (film / "timing.txt").read_text(encoding="utf-8-sig").split())
                corners = [list(map(float, row.split())) for row in (film / "screen-quad.txt").read_text().splitlines()]
                if (fps != 24 or count < 158 or len(corners) != 4
                        or any(len(point) != 2 or not all(0 < v < 1 for v in point) for point in corners)):
                    raise RuntimeError("Invalid portal film timing or measured screen projection.")
                for side in ("monitor", "room"):
                    expected = [f"{i:03d}-{side}.jpg" for i in range(count)]
                    actual = sorted(path.name for path in film.glob(f"*-{side}.jpg") if path.stat().st_size)
                    if actual != expected:
                        raise RuntimeError(f"Incomplete {side} portal film in {film}")
                print(f"{count} matched frames at {fps} fps: {film}")
        else:
            print(f"Motion frames: {frames}")
    finally:
        if stage.resolve().parent.parent == review:
            shutil.rmtree(stage)


if __name__ == "__main__":
    main()
