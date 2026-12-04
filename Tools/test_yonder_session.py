"""Run Kiroween's production host and headset transports on isolated loopback ports."""
import os
from pathlib import Path
import re
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "BlackGate"


def run():
    version_file = PROJECT / "ProjectSettings/ProjectVersion.txt"
    version = re.search(r"m_EditorVersion: (\S+)", version_file.read_text())[1]
    editor = Path(os.environ.get("UNITY_EDITOR_PATH",
        Path(os.environ["ProgramFiles"]) / "Unity/Hub/Editor" / version / "Editor/Unity.exe"))
    mono = editor.parent / "Data/MonoBleedingEdge"
    mono_exe = mono / "bin/mono.exe"
    assemblies = mono / "lib/mono/4.5"
    package = PROJECT / "Library/PackageCache"
    json = next(package.glob("com.unity.nuget.newtonsoft-json@*/Runtime/Newtonsoft.Json.dll"))
    flags = subprocess.CREATE_NO_WINDOW | subprocess.IDLE_PRIORITY_CLASS
    env = dict(os.environ, DOTNET_PROCESSOR_COUNT="1", OMP_NUM_THREADS="1")
    sources = [
        PROJECT / "Assets/BlackGate/Display/Protocol.cs",
        PROJECT / "Assets/BlackGate/YonderSession.cs",
        ROOT / "Tools/YonderSessionChecks.cs",
    ]
    with tempfile.TemporaryDirectory(prefix="kiroween-yonder-check-") as temp:
        dest = Path(temp)
        dependency = dest / json.name
        shutil.copyfile(json, dependency)
        target = dest / "transport-check.exe"
        def invoke(command, timeout):
            result = subprocess.run(command, cwd=dest, env=env, creationflags=flags,
                                    stdout=subprocess.PIPE, stderr=subprocess.STDOUT, timeout=timeout)
            output = result.stdout.decode("utf-8-sig", errors="replace").strip()
            if output:
                print(output.lstrip("\ufeff").encode("ascii","backslashreplace").decode())
            result.check_returncode()

        invoke([mono_exe, assemblies / "csc.exe", "-nologo", "-langversion:latest",
                f"-r:{assemblies / 'Facades/netstandard.dll'}", f"-r:{dependency}",
                f"-out:{target}", *sources], 60)
        invoke([mono_exe, target], 45)


if __name__ == "__main__":
    run()
