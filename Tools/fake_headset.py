"""Exercise the Quest-to-PC Yonder session. Run --help for routes and optional marker checks."""
import getpass
import os
from pathlib import Path
import shutil
import subprocess
import sys


def main():
    node = shutil.which("node")
    if not node:
        sys.exit("Install Node.js 22 or later to run this WebSocket QA client.")
    args = sys.argv[1:]
    env = dict(os.environ)
    if "--pair" in args and "KIROWEEN_QA_PAIR_CODE" not in env:
        env["KIROWEEN_QA_PAIR_CODE"] = getpass.getpass("Six-digit Wi-Fi pairing code on the game screen: ")
    proc = subprocess.run([node, str(Path(__file__).with_suffix(".mjs")), *args], env=env)
    return proc.returncode


if __name__ == "__main__":
    sys.exit(main())
