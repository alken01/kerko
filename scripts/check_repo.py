import os
import re
import subprocess
from pathlib import Path


def git(*args):
    return subprocess.check_output(["git", *args], text=True)


def check_messages(base, head):
    for message in git("log", "--no-merges", "--format=%B%x00", f"{base}..{head}").split("\0"):
        message = message.strip("\n")
        if message and not re.fullmatch(
            r"(feat|fix|perf|ci|chore|test|refactor|docs|build|style|revert)"
            r"(?:\([^\n()]+\))?!?: \S.*", message
        ):
            yield "Use a one-line conventional commit without trailers"


def check_files(paths):
    for path in paths:
        name = path.name.lower()
        if (name.endswith((".pem", ".db", ".db-shm", ".db-wal"))
                or name in {".env", ".env.local", "settings.local.json"}
                or (name.startswith("appsettings.") and name.endswith(".json")
                    and name not in {"appsettings.json", "appsettings.development.json"})
                or path.is_relative_to("backend/data")):
            yield f"{path}: local configuration, key or database in Git"

        if (path.suffix == ".cs" and path.is_relative_to("backend/Kerko")
                and "Migrations" not in path.parts and not path.is_symlink()):
            for number, line in enumerate(path.read_text().splitlines(), 1):
                if re.search(r"\bconst\s+string\b", line):
                    continue
                # Empty literal in a return, assignment or argument, outside line comments.
                if re.search(r'(?:\breturn|=>|[=(,?:])\s*""(?=\s*[,;)}:])', line.split("//")[0]):
                    yield f"{path}:{number}: use string.Empty"


def check_proxy(base, head):
    changed = git("diff", "--name-only", f"{base}...{head}").splitlines()
    if "backend/Kerko/Http/ClientInfo.cs" in changed:
        tests = git("diff", "-U0", f"{base}...{head}", "--", "backend/Kerko.Tests/*.cs")
        if not re.search(r"^\+(?![+]).*(?:X-Client-IP|X-Forwarded-For|GetClientIpAddress)", tests, re.M | re.I):
            yield "ClientInfo changes require a proxy regression test"


if __name__ == "__main__":
    errors = list(check_files(map(Path, git("ls-files", "-z").split("\0")[:-1])))
    if base := os.getenv("PR_BASE"):
        head = os.environ["PR_HEAD"]
        errors.extend(check_messages(base, head))
        errors.extend(check_proxy(base, head))
    if errors:
        raise SystemExit("\n".join(errors))
