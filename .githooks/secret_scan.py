"""Keeps credentials out of the repository.

  staged   scan the staged changes (git pre-commit hook), exit 1 on a finding
  tracked  scan every tracked file (manual audit), exit 1 on a finding
  hook     Claude Code PreToolUse hook for Edit/Write: reads the tool call on stdin, exit 2 blocks it

Findings name the file, line and rule, never the value. Firebase client configs (google-services.*,
GoogleService-Info.plist) may carry their Google API key: it is a public client identifier.
"""
import fnmatch
import json
import os
import pathlib
import re
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
EXTERNAL_ENV_DIR = ROOT.parent / ".env"
MAX_FILE_BYTES = 8 * 1024 * 1024
MIN_EXTERNAL_VALUE_LENGTH = 16

RULES = [
    ("Google API key", r"AIza[0-9A-Za-z_\-]{35}"),
    ("Google OAuth client secret", r"GOCSPX-[0-9A-Za-z_\-]{20,}"),
    ("Google refresh token", r"\b1//[0-9A-Za-z_\-]{40,}"),
    ("Google access token", r"\bya29\.[0-9A-Za-z_\-]{20,}"),
    ("private key block", r"-----BEGIN [A-Z ]*PRIVATE KEY-----"),
    ("service account key", r'"private_key_id"\s*:'),
    ("Wildery RemoteConfig live key", r"\bwrc_live_[0-9A-Za-z_\-]{12,}"),
    ("GitHub token", r"\b(?:gh[pousr]_[0-9A-Za-z]{36,}|github_pat_[0-9A-Za-z_]{40,})"),
    ("Slack token", r"\bxox[baprs]-[0-9A-Za-z\-]{20,}"),
    ("AWS access key", r"\bAKIA[0-9A-Z]{16}\b"),
    ("Anthropic or OpenAI key", r"\bsk-[0-9A-Za-z_\-]{32,}"),
    ("Trello token", r"\bATTA[0-9a-f]{60,}"),
]
COMPILED = [(name, re.compile(pattern)) for name, pattern in RULES]

BLOCKED_NAMES = [
    ".env", ".env.*", "*.env", "*credentials*.json", "*client_secret*.json",
    "service-account*.json", "*.pem", "*.p12", "*.pfx", "*.keystore", "*.jks",
]
ALLOWED_NAMES = [".env.example"]
FIREBASE_CONFIGS = ["google-services.json", "google-services.xml", "google-services-desktop.json", "GoogleService-Info.plist"]
CLIENT_KEY_RULE = "Google API key"
SECRET_KEY_NAME = re.compile(r"SECRET|TOKEN|KEY|PASSWORD", re.IGNORECASE)


def external_values():
    values = []
    if not EXTERNAL_ENV_DIR.is_dir():
        return values
    for path in EXTERNAL_ENV_DIR.glob("*.env"):
        try:
            text = path.read_text(encoding="utf-8", errors="replace")
        except OSError:
            continue
        for key, value in re.findall(r"(?m)^([A-Za-z_][A-Za-z0-9_]*)=(.*)$", text):
            value = value.strip().strip("'\"")
            if SECRET_KEY_NAME.search(key) and len(value) >= MIN_EXTERNAL_VALUE_LENGTH:
                values.append((f"value of {key} from {EXTERNAL_ENV_DIR.name}/{path.name}", value))
    return values


def blocked_name(path):
    name = pathlib.PurePath(path.replace("\\", "/")).name
    if any(fnmatch.fnmatch(name, pattern) for pattern in ALLOWED_NAMES):
        return False
    return any(fnmatch.fnmatch(name.lower(), pattern) for pattern in BLOCKED_NAMES)


def firebase_config(path):
    return pathlib.PurePath(path.replace("\\", "/")).name in FIREBASE_CONFIGS


def line_findings(line, externals, path=""):
    skip = CLIENT_KEY_RULE if firebase_config(path) else None
    found = [name for name, regex in COMPILED if name != skip and regex.search(line)]
    found += [name for name, value in externals if value in line]
    return found


def git(*args):
    return subprocess.run(["git", "-C", str(ROOT), *args], capture_output=True).stdout


def scan_staged(externals):
    findings = []
    names = git("diff", "--cached", "--name-only", "--diff-filter=ACMR", "-z").decode("utf-8", "replace")
    for path in filter(None, names.split("\0")):
        if blocked_name(path):
            findings.append(f"{path}: file name is on the credentials block list")
    diff = git("diff", "--cached", "-U0", "--no-color", "--diff-filter=ACMR").decode("utf-8", "replace")
    path, line_number = "?", 0
    for line in diff.splitlines():
        if line.startswith("+++ "):
            path = line[6:] if line.startswith("+++ b/") else line[4:]
        elif line.startswith("@@"):
            match = re.search(r"\+(\d+)", line)
            line_number = int(match.group(1)) if match else 0
        elif line.startswith("+"):
            for rule in line_findings(line[1:], externals, path):
                findings.append(f"{path}:{line_number}: {rule}")
            line_number += 1
    return findings


def scan_tracked(externals):
    findings = []
    names = git("ls-files", "-z").decode("utf-8", "replace")
    for path in filter(None, names.split("\0")):
        if blocked_name(path):
            findings.append(f"{path}: file name is on the credentials block list")
        full = ROOT / path
        try:
            if full.stat().st_size > MAX_FILE_BYTES:
                continue
            data = full.read_bytes()
        except OSError:
            continue
        if b"\0" in data[:8192]:
            continue
        for number, line in enumerate(data.decode("utf-8", "replace").splitlines(), 1):
            for rule in line_findings(line, externals, path):
                findings.append(f"{path}:{number}: {rule}")
    return findings


def inside_repo(path):
    target = os.path.normcase(os.path.abspath(path))
    root = os.path.normcase(str(ROOT))
    return target == root or target.startswith(root + os.sep)


def scan_tool_call(externals):
    try:
        data = json.load(sys.stdin)
    except ValueError:
        return []
    tool_input = data.get("tool_input") or {}
    path = tool_input.get("file_path") or tool_input.get("notebook_path") or ""
    if not path or not inside_repo(path):
        return []
    findings = []
    if blocked_name(path):
        findings.append(f"{path}: file name is on the credentials block list")
    texts = [tool_input.get(key) for key in ("content", "new_string", "new_source")]
    texts += [edit.get("new_string") for edit in tool_input.get("edits") or [] if isinstance(edit, dict)]
    for text in texts:
        if not isinstance(text, str):
            continue
        for number, line in enumerate(text.splitlines(), 1):
            for rule in line_findings(line, externals, path):
                findings.append(f"{path}: line {number} of the new text: {rule}")
    return findings


def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else ""
    externals = external_values()
    if mode == "staged":
        findings, code = scan_staged(externals), 1
    elif mode == "tracked":
        findings, code = scan_tracked(externals), 1
    elif mode == "hook":
        findings, code = scan_tool_call(externals), 2
    else:
        print(__doc__, file=sys.stderr)
        return 64
    if not findings:
        return 0
    print("Credentials must not enter the repository (they live in ../.env, outside it):", file=sys.stderr)
    for finding in findings:
        print("  " + finding, file=sys.stderr)
    return code


if __name__ == "__main__":
    sys.exit(main())
