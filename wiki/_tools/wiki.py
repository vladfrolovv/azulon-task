#!/usr/bin/env python3
"""Ignorant Games LLM-wiki tool (template: vault templates/game-repo, reference game Piece of Peace).

Project values (name, Unity folder, code root) come from wiki/_tools/wiki.json.

Commands: index, lint, check, stale, search, pages-for, new, log, stats, doctor, hook <event>.
Run `python wiki/_tools/wiki.py <command> -h` for details. Stdlib only.
"""
import argparse
import datetime
import fnmatch
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
WIKI = ROOT / "wiki"
INDEX = WIKI / "index.md"
LOG = WIKI / "log.md"
CODE_MAP = WIKI / "reference" / "code-map.md"
CONFIG_FILE = WIKI / "_tools" / "wiki.json"


def load_config():
    try:
        return json.loads(CONFIG_FILE.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return {}


CONFIG = load_config()
PROJECT = CONFIG.get("project") or ROOT.name
UNITY_DIR = CONFIG.get("unity_dir", "")
CODE_ROOT = CONFIG.get("code_root") or UNITY_DIR
TRACKED_ROOTS = tuple(dict.fromkeys(p for p in (UNITY_DIR, CODE_ROOT) if p))
SKILL_DIRS = (ROOT / ".claude" / "skills", Path.home() / ".claude" / "skills")
CODE_MAP_GROUPS = [
    ("Scripts/Runtime", (".cs",), True),
    ("Scripts/Editor", (".cs",), True),
    ("Shaders", (".shader", ".hlsl", ".cginc"), False),
    ("UI", (".uxml", ".uss", ".tss"), False),
    ("Configs", (".asset",), False),
]
GENERATED_PAGES = {"wiki/index.md", "wiki/reference/code-map.md"}
CS_TYPE = re.compile(
    r"^\s*(?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|unsafe|new)\s+)*"
    r"(class|struct|interface|enum|record)\s+([A-Za-z_]\w*)", re.M)

TYPE_BY_DIR = {
    "systems": "system",
    "concepts": "concept",
    "workflows": "workflow",
    "decisions": "decision",
    "reference": "reference",
    "solutions": "solution",
    "sources": "source",
    "queries": "query",
    "plans": "plan",
    "brainstorms": "brainstorm",
}
TOP_TYPES = {"overview.md": "overview", "SCHEMA.md": "schema"}
OWN_TYPES = {"overview", "schema", "system", "concept", "workflow", "decision", "reference", "source", "query"}
EXTERNAL_TYPES = {"solution", "plan", "brainstorm"}
REQUIRED_FIELDS = ("title", "type", "summary", "updated")
STATUSES = {"current", "draft", "stale", "superseded", "proposed", "accepted", "deprecated"}
SKIP_TOP = {"raw", "_tools", "_meta"}
NOT_PAGES = {"index.md", "log.md"}
LOG_OPS = {"bootstrap", "ingest", "update", "query", "lint", "decision", "concept", "refactor", "review"}
LOG_HEADING = re.compile(r"^## \[(\d{4}-\d{2}-\d{2})\] ([a-z-]+) \| (.+)$")
UNCOVERED_ROOTS = tuple("/".join(p for p in (CODE_ROOT, folder) if p) + "/" for folder in CONFIG.get("uncovered", ["Scripts", "Shaders"]))
UNCOVERED_EXT = (".cs", ".shader", ".hlsl", ".uxml", ".uss")
IGNORED_CHANGE_EXT = (".meta",)
MAX_PAGE_LINES = 600
MAX_SUMMARY = 220

SECTIONS = [
    ("overview", "Start here", ""),
    ("concept", "Concepts", "Game-design rules and cross-cutting ideas: the *what* and *why*."),
    ("system", "Systems", "One page per runtime subsystem: the *how*, with code links."),
    ("workflow", "Workflows", "Step-by-step procedures: build, test, tune, capture."),
    ("decision", "Decisions", "Architecture decision records: context, decision, consequences."),
    ("reference", "Reference", "Lookup tables: configs, keys, packages, file map."),
    ("solution", "Solutions", "Compounded learnings: bugs solved, patterns, conventions (ce-compound format)."),
    ("source", "Sources", "Summaries of the immutable raw sources in `wiki/raw/`."),
    ("query", "Queries", "Answers to questions that were worth filing back."),
    ("plan", "Plans", "Implementation plans (compound-engineering `ce-plan`)."),
    ("brainstorm", "Brainstorms", "Requirement explorations (compound-engineering `ce-brainstorm`)."),
]

TEMPLATES = {
    "system": ["Purpose", "How it works", "Key types and files", "Contracts and invariants", "Tunables", "Gotchas", "Related"],
    "concept": ["Player-facing rule", "Numbers", "How it is implemented", "Design intent", "Open questions", "Related"],
    "workflow": ["When to use", "Prerequisites", "Steps", "Verify", "Troubleshooting", "Related"],
    "decision": ["Context", "Decision", "Consequences", "Alternatives considered", "Related"],
    "reference": ["Table", "Related"],
    "source": ["What it is", "Key claims", "Where it lands in the wiki", "Contradictions with code", "Related"],
    "query": ["Question", "Answer", "Evidence", "Follow-ups"],
    "solution": ["Problem", "Symptoms", "Root cause", "Solution", "Prevention", "Related"],
    "overview": ["Summary"],
    "proposal": ["Problem", "Player-facing rule", "Numbers", "Derived numbers", "How it is implemented",
                 "Bot behaviour", "Design intent", "Alternatives considered", "Open questions", "Related"],
}


def raw_files():
    folder = WIKI / "raw"
    if not folder.exists():
        return []
    return sorted(posix(p.relative_to(ROOT)) for p in folder.rglob("*")
                  if p.is_file() and p.name not in ("README.md", ".gitkeep"))


def uningested_raw(pages):
    cited = {s.rstrip("/") for p in pages if p.type == "source" for s in p.sources}
    return [path for path in raw_files() if not any(source_matches(s, path) for s in cited)]


def configure_stdio():
    for stream in (sys.stdout, sys.stderr):
        try:
            stream.reconfigure(encoding="utf-8", errors="replace")
        except (AttributeError, ValueError):
            pass


def today():
    return datetime.date.today().isoformat()


def posix(path):
    return str(path).replace("\\", "/")


def unquote(value):
    value = value.strip()
    if len(value) >= 2 and value[0] == value[-1] and value[0] in "'\"":
        return value[1:-1]
    return value


def parse_inline_list(value):
    inner = value.strip()[1:-1]
    items, current, quote = [], "", None
    for ch in inner:
        if quote:
            if ch == quote:
                quote = None
            else:
                current += ch
        elif ch in "'\"":
            quote = ch
        elif ch == ",":
            items.append(current.strip())
            current = ""
        else:
            current += ch
    if current.strip():
        items.append(current.strip())
    return [item for item in items if item]


def parse_frontmatter(text):
    lines = text.splitlines()
    if not lines or lines[0].strip() != "---":
        return None, text
    end = next((i for i in range(1, len(lines)) if lines[i].strip() in ("---", "...")), None)
    if end is None:
        return None, text
    data, key, i, fm = {}, None, 0, lines[1:end]
    while i < len(fm):
        raw = fm[i]
        i += 1
        if not raw.strip() or raw.lstrip().startswith("#"):
            continue
        top = re.match(r"^([A-Za-z0-9_-]+):\s*(.*)$", raw)
        if top and not raw[0].isspace():
            key, value = top.group(1), top.group(2).strip()
            if value in (">", "|", ">-", "|-", ">+", "|+"):
                block = []
                while i < len(fm) and (not fm[i].strip() or fm[i][0].isspace()):
                    block.append(fm[i].strip())
                    i += 1
                data[key] = (" " if value.startswith(">") else "\n").join(b for b in block if b)
            elif value.startswith("[") and value.endswith("]"):
                data[key] = parse_inline_list(value)
            elif value:
                data[key] = unquote(value)
            else:
                data[key] = []
            continue
        item = re.match(r"^\s+-\s*(.*)$", raw)
        if item and key is not None:
            if not isinstance(data.get(key), list):
                data[key] = []
            data[key].append(unquote(item.group(1)))
    return data, "\n".join(lines[end + 1:])


def as_list(value):
    if value is None:
        return []
    if isinstance(value, list):
        return [v for v in value if isinstance(v, str) and v.strip()]
    return [value] if str(value).strip() else []


def as_text(value):
    if isinstance(value, list):
        return ", ".join(value)
    return (value or "").strip() if isinstance(value, str) else ""


def strip_code(text):
    text = re.sub(r"^(```|~~~).*?^\1[^\n]*$", "", text, flags=re.S | re.M)
    return re.sub(r"`[^`\n]*`", "", text)


LINK_RE = re.compile(r"!?\[(?:[^\]\\]|\\.)*\]\((<[^>]+>|[^)\s]+)(?:\s+\"[^\"]*\")?\)")


def extract_links(text):
    targets = []
    for match in LINK_RE.finditer(strip_code(text)):
        target = match.group(1)
        if target.startswith("<"):
            target = target[1:-1]
        targets.append(target)
    return targets


def is_external(target):
    return "://" in target or target.startswith(("mailto:", "#", "tel:", "data:"))


class Page:
    def __init__(self, path):
        self.path = path
        self.rel = path.relative_to(WIKI).as_posix()
        self.text = path.read_text(encoding="utf-8", errors="replace")
        self.fm, self.body = parse_frontmatter(self.text)
        self.meta = self.fm or {}

    @property
    def repo_path(self):
        return "wiki/" + self.rel

    @property
    def folder(self):
        parts = self.rel.split("/")
        return parts[0] if len(parts) > 1 else ""

    @property
    def expected_type(self):
        return TYPE_BY_DIR.get(self.folder) or TOP_TYPES.get(self.rel)

    @property
    def type(self):
        return as_text(self.meta.get("type")) or self.expected_type or "page"

    @property
    def title(self):
        title = as_text(self.meta.get("title"))
        if title:
            return title
        heading = re.search(r"^# (.+)$", self.body, re.M)
        return heading.group(1).strip() if heading else self.path.stem.replace("-", " ")

    @property
    def summary(self):
        summary = as_text(self.meta.get("summary")) or as_text(self.meta.get("description"))
        if summary:
            return summary
        for block in re.split(r"\n\s*\n", strip_code(self.body)):
            block = block.strip()
            if block and not block.startswith(("#", "|", "-", "*", ">", "<")):
                flat = " ".join(block.split())
                return flat if len(flat) <= 160 else flat[:157] + "..."
        return ""

    @property
    def status(self):
        return as_text(self.meta.get("status")) or "current"

    @property
    def sources(self):
        return [re.sub(r"^(\./)+", "", posix(s).strip()) for s in as_list(self.meta.get("sources"))]

    def links(self):
        return extract_links(self.body)


def iter_pages():
    if not WIKI.exists():
        return []
    pages = []
    for path in sorted(WIKI.rglob("*.md")):
        rel = path.relative_to(WIKI)
        parts = rel.parts
        if parts[0] in SKIP_TOP or any(p.startswith(".") for p in parts):
            continue
        if len(parts) == 1 and parts[0] in NOT_PAGES:
            continue
        pages.append(Page(path))
    return pages


def repo_rel(path_str):
    if not path_str:
        return None
    p = posix(path_str)
    drive = re.match(r"^/([a-zA-Z])/(.*)$", p)
    if drive:
        p = f"{drive.group(1)}:/{drive.group(2)}"
    candidate = Path(p)
    if not candidate.is_absolute():
        candidate = ROOT / candidate
    root = posix(ROOT.resolve()).rstrip("/")
    try:
        full = posix(candidate.resolve())
    except OSError:
        full = posix(candidate)
    if full.lower() == root.lower():
        return ""
    if full.lower().startswith(root.lower() + "/"):
        return full[len(root) + 1:]
    return None


def is_page_path(rel):
    if not rel or not rel.startswith("wiki/") or not rel.endswith(".md"):
        return False
    parts = rel.split("/")[1:]
    if parts[0] in SKIP_TOP or any(p.startswith(".") for p in parts):
        return False
    return not (len(parts) == 1 and parts[0] in NOT_PAGES)


def has_glob(source):
    return any(ch in source for ch in "*?[")


def source_matches(source, path):
    s, p = source.rstrip("/").lower(), path.lower()
    if has_glob(s):
        return fnmatch.fnmatch(p, s) or fnmatch.fnmatch(p, s + "/*")
    return p == s or p.startswith(s + "/")


def source_exists(source):
    if has_glob(source):
        return any(ROOT.glob(source))
    return (ROOT / source).exists()


def pages_covering(path, pages=None):
    pages = iter_pages() if pages is None else pages
    return [page for page in pages if any(source_matches(s, path) for s in page.sources)]


def git(*args):
    try:
        result = subprocess.run(
            ["git", "-c", "core.quotePath=false", *args],
            cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace", timeout=30,
        )
    except (OSError, subprocess.TimeoutExpired):
        return None
    return result.stdout if result.returncode == 0 else None


def git_head():
    out = git("rev-parse", "HEAD")
    return out.strip() if out else None


def dirty_files():
    out = git("status", "--porcelain=v1", "-uall")
    files = set()
    for line in (out or "").splitlines():
        if len(line) < 4:
            continue
        path = line[3:]
        if " -> " in path:
            path = path.split(" -> ", 1)[1]
        files.add(unquote(path))
    return files


def last_commit_times():
    out = git("log", "--format=@%ct", "--name-only", "--", "wiki", *TRACKED_ROOTS, "CLAUDE.md", "CONCEPTS.md")
    times, current = {}, 0
    for line in (out or "").splitlines():
        if line.startswith("@"):
            current = int(line[1:])
        elif line.strip() and not line.endswith(IGNORED_CHANGE_EXT):
            times.setdefault(line.strip(), current)
    return times


def commits_by_file():
    out = git("log", "--format=@%H", "--name-only", "--", "wiki", *TRACKED_ROOTS, "CLAUDE.md", "CONCEPTS.md", ".claude")
    files, current = {}, None
    for line in (out or "").splitlines():
        if line.startswith("@"):
            current = line[1:].strip()
        elif line.strip() and current and not line.endswith(IGNORED_CHANGE_EXT):
            files.setdefault(line.strip(), []).append(current)
    return files


def stale_pages(pages=None):
    pages = iter_pages() if pages is None else pages
    history, dirty = commits_by_file(), dirty_files()
    ancestors_of = {}
    result = []
    for page in pages:
        if not page.sources:
            continue
        page_dirty = page.repo_path in dirty
        page_commits = history.get(page.repo_path, [])
        changed = set()
        if not page_dirty:
            if page_commits:
                last = page_commits[0]
                if last not in ancestors_of:
                    ancestors_of[last] = set((git("rev-list", last) or "").split())
                seen = ancestors_of[last]
            else:
                seen = set()
            for path, commits in history.items():
                if any(c not in seen for c in commits) and any(source_matches(s, path) for s in page.sources):
                    changed.add(path)
        if not page_dirty:
            for path in dirty:
                if not path.endswith(IGNORED_CHANGE_EXT) and any(source_matches(s, path) for s in page.sources):
                    changed.add(path)
        if changed:
            result.append((page, sorted(changed)))
    return result


def build_index(pages):
    by_type = {}
    for page in pages:
        by_type.setdefault(page.type, []).append(page)
    counts = [f"{len(by_type[t])} {name.lower()}" for t, name, _ in SECTIONS if by_type.get(t)]
    lines = [
        "<!-- GENERATED by wiki/_tools/wiki.py index. Do not edit: change page frontmatter (title, summary) instead. -->",
        f"# {PROJECT} wiki: index",
        "",
        "Read this first, then open only the pages you need. Every page appears once with its one-line summary.",
        "Conventions: [SCHEMA.md](SCHEMA.md) · History: [log.md](log.md) · Glossary: [CONCEPTS.md](../CONCEPTS.md) · Agent rules: [CLAUDE.md](../CLAUDE.md)",
        "",
        f"**{len(pages)} pages**: " + ", ".join(counts) if counts else "**0 pages**",
    ]
    known = {t for t, _, _ in SECTIONS} | {"schema"}
    extra = sorted(t for t in by_type if t not in known)
    for page_type, name, blurb in SECTIONS + [(t, t.capitalize(), "") for t in extra]:
        group = by_type.get(page_type, [])
        if page_type == "overview":
            group = group + by_type.get("schema", [])
        if not group:
            continue
        lines += ["", f"## {name}"]
        if blurb:
            lines += ["", blurb]
        lines.append("")
        for page in sorted(group, key=lambda p: (p.folder, p.title.lower())):
            status = f" _({page.status})_" if page.status not in ("current", "accepted") else ""
            summary = f": {page.summary}" if page.summary else ""
            lines.append(f"- [{page.title}]({page.rel}){status}{summary}")
    coverage = {}
    for page in pages:
        for source in page.sources:
            coverage.setdefault(source.rstrip("/"), []).append(page)
    if coverage:
        lines += ["", "## Code → pages", "", "Which pages document which code (from each page's `sources`). "
                  "Lookup: `python wiki/_tools/wiki.py pages-for <path>`.", "",
                  "| Source | Pages |", "| --- | --- |"]
        for source in sorted(coverage, key=str.lower):
            refs = ", ".join(f"[{p.title}]({p.rel})" for p in sorted(coverage[source], key=lambda p: p.rel))
            lines.append(f"| `{source}` | {refs} |")
    return "\n".join(lines) + "\n"


def relative_link(target, start_dir):
    return posix(os.path.relpath(str(target), str(start_dir)))


def code_files(folder, extensions, recursive):
    base = ROOT / CODE_ROOT / folder
    if not base.exists():
        return []
    walker = base.rglob("*") if recursive else base.glob("*")
    return sorted((p for p in walker if p.is_file() and p.suffix.lower() in extensions), key=lambda p: posix(p).lower())


def cs_types(path):
    try:
        text = path.read_text(encoding="utf-8", errors="replace")
    except OSError:
        return ""
    found = []
    for kind, name in CS_TYPE.findall(text):
        label = f"`{name}`" if kind == "class" else f"`{name}` ({kind})"
        if label not in found:
            found.append(label)
    return ", ".join(found)


def build_code_map_body(pages):
    documenting = [p for p in pages if p.sources and p.repo_path not in GENERATED_PAGES]
    sections, uncovered, total = [], [], 0
    for folder, extensions, is_code in CODE_MAP_GROUPS:
        files = code_files(folder, extensions, recursive=True)
        groups = {}
        for path in files:
            rel = posix(path.relative_to(ROOT / CODE_ROOT / folder))
            group = rel.split("/")[0] if is_code and "/" in rel else ""
            groups.setdefault(group, []).append(path)
        for group in sorted(groups, key=str.lower):
            title = f"{folder}/{group}" if group else folder
            header = "| File | Types | Documented by |" if is_code else "| File | Documented by |"
            rows = [f"## {title}", "", header, "| --- | --- | --- |" if is_code else "| --- | --- |"]
            for path in groups[group]:
                total += 1
                repo = posix(path.relative_to(ROOT))
                covering = [p for p in documenting if any(source_matches(s, repo) for s in p.sources)]
                owners = ", ".join(f"[{p.title}]({relative_link(p.path, CODE_MAP.parent)})"
                                   for p in sorted(covering, key=lambda p: p.rel)) or "—"
                if not covering:
                    uncovered.append(repo)
                link = f"[{path.name}]({relative_link(path, CODE_MAP.parent)})"
                rows.append(f"| {link} | {cs_types(path) or '—'} | {owners} |" if is_code else f"| {link} | {owners} |")
            sections.append("\n".join(rows))
    lines = [
        "<!-- GENERATED by wiki/_tools/wiki.py index from the file system and page `sources`. Do not edit. -->",
        "# Code map",
        "",
        f"Every source, shader, UI and config file under `{CODE_ROOT}` with the wiki pages whose `sources` cover it. "
        f"{total} files, {len(uncovered)} not covered by any page.",
        "",
        "To document an uncovered file, add it (or its folder) to the `sources` of the page that owns it, "
        "or create a page with `python wiki/_tools/wiki.py new`.",
    ]
    if uncovered:
        lines += ["", "## Not covered by any page", ""] + [f"- `{path}`" for path in uncovered]
    lines += [""] + ["\n\n".join(sections)] + ["", "## Related", "",
                                              "- [Overview](../overview.md)", "- [Wiki index](../index.md)"]
    return "\n".join(lines) + "\n"


def write_code_map(pages=None):
    pages = iter_pages() if pages is None else pages
    body = build_code_map_body(pages)
    if CODE_MAP.exists():
        fm, current_body = parse_frontmatter(CODE_MAP.read_text(encoding="utf-8"))
        if fm and "generated" in fm and current_body.strip("\n") == body.strip("\n"):
            return False
    front = [
        "---",
        "title: Code map",
        "type: reference",
        "summary: Generated map of every script, shader, UI and config file to the wiki pages that document it, "
        "with a list of files no page covers yet.",
        f"updated: {today()}",
        "status: current",
        "generated: true",
        "tags: [reference, codebase, generated]",
        "---",
        "",
    ]
    CODE_MAP.parent.mkdir(parents=True, exist_ok=True)
    CODE_MAP.write_text("\n".join(front) + body, encoding="utf-8", newline="\n")
    return True


def code_map_current(pages):
    if not CODE_MAP.exists():
        return False
    fm, body = parse_frontmatter(CODE_MAP.read_text(encoding="utf-8"))
    return bool(fm) and "generated" in fm and body.strip("\n") == build_code_map_body(pages).strip("\n")


def write_index(pages=None):
    pages = iter_pages() if pages is None else pages
    map_changed = write_code_map(pages)
    if map_changed:
        pages = iter_pages()
    content = build_index(pages)
    current = INDEX.read_text(encoding="utf-8") if INDEX.exists() else None
    if current != content:
        INDEX.write_text(content, encoding="utf-8", newline="\n")
        return True
    return map_changed


def lint_page(page, all_rels, errors, warnings):
    where = page.repo_path
    if page.fm is None:
        (warnings if page.type in EXTERNAL_TYPES else errors).append(f"{where}: missing YAML frontmatter")
    elif page.type not in EXTERNAL_TYPES:
        for field in REQUIRED_FIELDS:
            if not as_text(page.meta.get(field)):
                errors.append(f"{where}: frontmatter field `{field}` is missing or empty")
    if page.fm is not None:
        declared = as_text(page.meta.get("type"))
        if declared and declared not in OWN_TYPES | EXTERNAL_TYPES:
            errors.append(f"{where}: unknown type `{declared}`")
        if declared and page.expected_type and declared != page.expected_type:
            warnings.append(f"{where}: type `{declared}` but folder implies `{page.expected_type}`")
        status = as_text(page.meta.get("status"))
        if status and status not in STATUSES:
            warnings.append(f"{where}: unknown status `{status}` (use {', '.join(sorted(STATUSES))})")
        updated = as_text(page.meta.get("updated"))
        if updated and not re.match(r"^\d{4}-\d{2}-\d{2}$", updated):
            errors.append(f"{where}: `updated` must be YYYY-MM-DD")
        if len(page.summary) > MAX_SUMMARY:
            warnings.append(f"{where}: summary longer than {MAX_SUMMARY} chars")
        for source in page.sources:
            if not source_exists(source):
                errors.append(f"{where}: source `{source}` does not exist (moved or deleted? update the page)")
        broad = [s for s in page.sources if not has_glob(s)
                 and any(f"{CODE_ROOT}/Scripts/{area}/".startswith(s.rstrip("/") + "/") for area in ("Runtime", "Editor"))]
        if broad:
            warnings.append(f"{where}: sources {', '.join(broad)} are too broad; the hooks will name this page on every "
                            "edit under them. List the specific folders or files the page documents")
    for field in unquoted_colon_fields(page.text):
        errors.append(f"{where}: frontmatter `{field}` contains ': ' unquoted, which is invalid YAML; wrap the value in double quotes")
    if not page.expected_type:
        warnings.append(f"{where}: not inside a typed folder ({', '.join(sorted(TYPE_BY_DIR))})")
    if re.search(r"\[\[[^\]]+\]\]", strip_code(page.body)):
        warnings.append(f"{where}: uses [[wikilinks]]; use relative markdown links so tools can check them")
    for target in page.links():
        if is_external(target):
            continue
        clean = target.split("#", 1)[0].split("?", 1)[0].replace("%20", " ")
        if not clean:
            continue
        resolved = (page.path.parent / clean).resolve()
        rel = repo_rel(str(resolved))
        if rel is None:
            warnings.append(f"{where}: link `{target}` points outside the repo")
        elif not resolved.exists():
            errors.append(f"{where}: broken link `{target}`")
    line_count = page.text.count("\n") + 1
    if line_count > MAX_PAGE_LINES:
        warnings.append(f"{where}: {line_count} lines; split it (max {MAX_PAGE_LINES})")


def lint_log(errors, warnings):
    if not LOG.exists():
        errors.append("wiki/log.md is missing")
        return
    for number, line in enumerate(LOG.read_text(encoding="utf-8").splitlines(), 1):
        if line.startswith("## "):
            match = LOG_HEADING.match(line)
            if not match:
                errors.append(f"wiki/log.md:{number}: heading must be `## [YYYY-MM-DD] <op> | <title>`")
            elif match.group(2) not in LOG_OPS:
                warnings.append(f"wiki/log.md:{number}: unknown op `{match.group(2)}` (use {', '.join(sorted(LOG_OPS))})")


def run_lint(only=None, check_index=True, orphans=True):
    pages = iter_pages()
    errors, warnings = [], []
    rels = {p.rel for p in pages}
    targets = [p for p in pages if only is None or p.repo_path in only]
    for page in targets:
        lint_page(page, rels, errors, warnings)
    titles = {}
    for page in pages:
        titles.setdefault(page.title.lower(), []).append(page.repo_path)
    for title, paths in titles.items():
        if len(paths) > 1 and (only is None or any(p in only for p in paths)):
            warnings.append(f"duplicate title `{title}`: {', '.join(paths)}")
    if only is None:
        lint_log(errors, warnings)
        if not (WIKI / "SCHEMA.md").exists():
            errors.append("wiki/SCHEMA.md is missing")
        for path in uningested_raw(pages):
            warnings.append(f"{path}: raw source not ingested (no wiki/sources/ page lists it); use the wiki-ingest skill")
    if orphans and only is None:
        inbound = {p.rel: 0 for p in pages}
        for page in pages:
            for target in page.links():
                if is_external(target):
                    continue
                resolved = (page.path.parent / target.split("#", 1)[0]).resolve()
                try:
                    key = resolved.relative_to(WIKI.resolve()).as_posix()
                except ValueError:
                    continue
                if key in inbound and key != page.rel:
                    inbound[key] += 1
        for rel, count in inbound.items():
            if count == 0 and rel not in TOP_TYPES:
                warnings.append(f"wiki/{rel}: orphan (no other page links to it)")
    if check_index and only is None and INDEX.exists() and INDEX.read_text(encoding="utf-8") != build_index(pages):
        errors.append("wiki/index.md is out of date: run `python wiki/_tools/wiki.py index`")
    if check_index and not INDEX.exists():
        errors.append("wiki/index.md is missing: run `python wiki/_tools/wiki.py index`")
    if check_index and only is None and not code_map_current(pages):
        errors.append("wiki/reference/code-map.md is out of date: run `python wiki/_tools/wiki.py index`")
    return errors, warnings


def print_report(errors, warnings, quiet_ok=False):
    for message in errors:
        print(f"ERROR   {message}")
    for message in warnings:
        print(f"warning {message}")
    if not quiet_ok or errors or warnings:
        print(f"{len(errors)} error(s), {len(warnings)} warning(s)")


def cmd_index(args):
    pages = iter_pages()
    if args.check:
        ok = INDEX.exists() and INDEX.read_text(encoding="utf-8") == build_index(pages) and code_map_current(pages)
        print("index and code map up to date" if ok else "out of date: run `python wiki/_tools/wiki.py index`")
        return 0 if ok else 1
    changed = write_index(pages)
    print(f"{'wrote' if changed else 'unchanged'} wiki/index.md and wiki/reference/code-map.md ({len(iter_pages())} pages)")
    return 0


def cmd_lint(args):
    only = {repo_rel(p) for p in args.paths} if args.paths else None
    if args.fix:
        fixed = [p.repo_path for p in iter_pages() if (only is None or p.repo_path in only) and quote_unsafe_fields(p.path)]
        for path in fixed:
            print(f"fixed   {path}: quoted frontmatter values containing ': '")
        write_index()
    errors, warnings = run_lint(only=only)
    if args.stale:
        for page, changed in stale_pages():
            warnings.append(f"{page.repo_path}: stale, sources changed after the page: {', '.join(changed[:5])}"
                            + (" ..." if len(changed) > 5 else ""))
    if args.json:
        print(json.dumps({"errors": errors, "warnings": warnings}, indent=2))
    else:
        print_report(errors, warnings)
    return 1 if errors or (args.strict and warnings) else 0


def cmd_check(args):
    errors, warnings = run_lint()
    print_report(errors, warnings)
    return 1 if errors else 0


def cmd_stale(args):
    result = stale_pages()
    if args.json:
        print(json.dumps([{"page": p.repo_path, "changed": c} for p, c in result], indent=2))
        return 0
    if not result:
        print("no stale pages")
    for page, changed in result:
        print(f"{page.repo_path}  ({page.title})")
        for path in changed[:8]:
            print(f"    changed: {path}")
        if len(changed) > 8:
            print(f"    ... {len(changed) - 8} more")
    return 0


def tokenize(text):
    return [t for t in re.findall(r"[a-z0-9]+", text.lower()) if len(t) > 1]


def split_camel(text):
    return re.sub(r"([a-z0-9])([A-Z])", r"\1 \2", text)


def cmd_search(args):
    terms = tokenize(split_camel(" ".join(args.query)))
    if not terms:
        print("empty query")
        return 1
    scored = []
    for page in iter_pages():
        title = tokenize(split_camel(page.title))
        summary = tokenize(split_camel(page.summary))
        headings = tokenize(split_camel(" ".join(re.findall(r"^#+ (.+)$", page.body, re.M))))
        body = tokenize(split_camel(page.body))
        sources = tokenize(" ".join(page.sources))
        score = 0
        for term in terms:
            score += 8 * title.count(term) + 4 * summary.count(term) + 3 * headings.count(term)
            score += 2 * min(sources.count(term), 3) + min(body.count(term), 10)
        matched = sum(1 for term in terms if term in title + summary + headings + body + sources)
        if score:
            scored.append((score * matched, page))
    scored.sort(key=lambda item: -item[0])
    if not scored:
        print("no matches")
    for score, page in scored[: args.limit]:
        print(f"{page.repo_path}  [{page.type}] {page.title}: {page.summary}")
        if args.lines:
            shown = 0
            for number, line in enumerate(page.text.splitlines(), 1):
                if shown < 3 and any(t in line.lower() for t in terms) and not line.startswith("---"):
                    print(f"    {number}: {line.strip()[:160]}")
                    shown += 1
    return 0


def cmd_pages_for(args):
    pages = iter_pages()
    for raw in args.paths:
        rel = repo_rel(raw) or posix(raw)
        covering = pages_covering(rel, pages)
        print(f"{rel}:")
        if not covering:
            print("    (no wiki page lists this path in `sources`)")
        for page in covering:
            print(f"    {page.repo_path}  {page.title}")
    return 0


def slugify(text):
    return re.sub(r"[^a-z0-9]+", "-", text.lower()).strip("-")


YAML_UNSAFE_START = tuple("-?:,[]{}#&*!|>'\"%@`")


def yaml_needs_quotes(value):
    return bool(value) and (": " in value or " #" in value or value.startswith(YAML_UNSAFE_START) or value != value.strip())


def yaml_scalar(value):
    if not yaml_needs_quotes(value):
        return value
    return '"' + value.replace("\\", "\\\\").replace('"', '\\"') + '"'


def quote_unsafe_fields(path):
    text = path.read_text(encoding="utf-8")
    lines = text.split("\n")
    if not lines or lines[0].strip() != "---":
        return False
    changed = False
    for i in range(1, len(lines)):
        if lines[i].strip() in ("---", "..."):
            break
        match = re.match(r"^([A-Za-z0-9_-]+):\s+(.+?)\s*$", lines[i])
        if match and not match.group(2).startswith(("'", '"', "[", "|", ">")) and ": " in match.group(2):
            lines[i] = f"{match.group(1)}: {yaml_scalar(match.group(2))}"
            changed = True
    if changed:
        path.write_text("\n".join(lines), encoding="utf-8", newline="\n")
    return changed


def unquoted_colon_fields(text):
    lines = text.splitlines()
    if not lines or lines[0].strip() != "---":
        return []
    found = []
    for line in lines[1:]:
        if line.strip() in ("---", "..."):
            break
        match = re.match(r"^([A-Za-z0-9_-]+):\s+(.+)$", line)
        if match and not match.group(2).startswith(("'", '"', "[", "|", ">")) and ": " in match.group(2):
            found.append(match.group(1))
    return found


def cmd_new(args):
    folder = next((d for d, t in TYPE_BY_DIR.items() if t == args.type), None)
    if args.type == "overview" or folder is None:
        print(f"unsupported type `{args.type}`; use one of {', '.join(sorted(TYPE_BY_DIR.values()))}")
        return 1
    slug = slugify(args.slug)
    path = WIKI / folder / f"{slug}.md"
    if path.exists():
        print(f"exists: {posix(path.relative_to(ROOT))}")
        return 1
    path.parent.mkdir(parents=True, exist_ok=True)
    fm = ["---", f"title: {yaml_scalar(args.title)}", f"type: {args.type}",
          f"summary: {yaml_scalar(args.summary or '')}".rstrip()]
    if args.sources:
        fm.append("sources:")
        fm += [f"  - {posix(s)}" for s in args.sources]
    fm += [f"status: {args.status}", f"updated: {today()}"]
    if args.tags:
        fm.append(f"tags: [{', '.join(args.tags)}]")
    if args.type == "solution":
        fm += [f"date: {today()}", "module: ", "problem_type: ", "component: ", "severity: "]
    fm.append("---")
    body = [f"# {args.title}", ""]
    template = "proposal" if args.type == "concept" and args.status in ("draft", "proposed") else args.type
    for heading in TEMPLATES.get(template, ["Summary"]):
        body += [f"## {heading}", "", ""]
    path.write_text("\n".join(fm + body).rstrip() + "\n", encoding="utf-8", newline="\n")
    write_index()
    print(f"created {posix(path.relative_to(ROOT))}")
    return 0


def ensure_log():
    if not LOG.exists():
        LOG.write_text(
            "# Wiki log\n\nAppend-only. Newest at the bottom. Heading format: `## [YYYY-MM-DD] <op> | <title>`; "
            "ops: " + ", ".join(sorted(LOG_OPS)) + ". Use `python wiki/_tools/wiki.py log` to append.\n",
            encoding="utf-8", newline="\n",
        )


def cmd_log(args):
    if args.op not in LOG_OPS:
        print(f"unknown op `{args.op}`; use one of {', '.join(sorted(LOG_OPS))}")
        return 1
    ensure_log()
    entry = [f"## [{args.date or today()}] {args.op} | {args.title}"]
    if args.by:
        entry.append(f"- by: {args.by}")
    if args.pages:
        entry.append("- pages: " + ", ".join(posix(p).replace("wiki/", "", 1) for p in args.pages))
    if args.sources:
        entry.append("- sources: " + ", ".join(posix(s) for s in args.sources))
    if args.note:
        entry.append(f"- note: {args.note}")
    text = LOG.read_text(encoding="utf-8").rstrip("\n")
    LOG.write_text(text + "\n\n" + "\n".join(entry) + "\n", encoding="utf-8", newline="\n")
    print(entry[0])
    return 0


def type_counts(pages):
    counts = {}
    for page in pages:
        counts[page.type] = counts.get(page.type, 0) + 1
    return counts


def cmd_stats(args):
    pages = iter_pages()
    counts = type_counts(pages)
    print(f"{len(pages)} pages: " + ", ".join(f"{v} {k}" for k, v in sorted(counts.items())))
    covered = sum(1 for p in pages if p.sources)
    print(f"{covered} pages declare sources")
    raw = [p for p in (WIKI / "raw").rglob("*") if p.is_file() and p.name != ".gitkeep"] if (WIKI / "raw").exists() else []
    print(f"{len(raw)} raw source file(s)")
    if LOG.exists():
        entries = [line for line in LOG.read_text(encoding="utf-8").splitlines() if LOG_HEADING.match(line)]
        print(f"{len(entries)} log entries" + (f"; last: {entries[-1][3:]}" if entries else ""))
    return 0


REQUIRED_SKILLS = ("wiki-query", "wiki-ingest", "wiki-sync", "wiki-lint", "write-docs", "concept-design")
REQUIRED_AGENTS = ("wiki-scout", "wiki-writer", "wiki-auditor")
REQUIRED_HOOKS = ("SessionStart", "PreToolUse", "PostToolUse", "Stop", "SubagentStop")


def skill_file(skill):
    return next((d / skill / "SKILL.md" for d in SKILL_DIRS if (d / skill / "SKILL.md").exists()), None)


def doctor_findings():
    problems, notes = [], []
    if sys.version_info < (3, 8):
        problems.append("python >= 3.8 required")
    settings = ROOT / ".claude" / "settings.json"
    try:
        hooks = json.loads(settings.read_text(encoding="utf-8")).get("hooks", {})
        for event in REQUIRED_HOOKS:
            commands = [h.get("command", "") for block in hooks.get(event, []) for h in block.get("hooks", [])]
            if not any("wiki.py" in c for c in commands):
                problems.append(f".claude/settings.json: no wiki.py hook on {event}")
    except (OSError, ValueError) as error:
        problems.append(f".claude/settings.json unreadable: {error}")
    for skill in REQUIRED_SKILLS:
        if not skill_file(skill):
            problems.append(f"missing skill {skill}: not in .claude/skills or ~/.claude/skills (vault: scripts/skills.py link or sync)")
    for agent in REQUIRED_AGENTS:
        if not (ROOT / ".claude" / "agents" / f"{agent}.md").exists():
            problems.append(f"missing agent .claude/agents/{agent}.md")
    claude_md = ROOT / "CLAUDE.md"
    if not claude_md.exists() or "wiki/index.md" not in claude_md.read_text(encoding="utf-8"):
        problems.append("CLAUDE.md does not point agents at wiki/index.md")
    ce_config = ROOT / ".compound-engineering" / "config.yaml"
    if not ce_config.exists() or not re.search(r"^docs_root:\s*wiki\s*$", ce_config.read_text(encoding="utf-8"), re.M):
        problems.append(".compound-engineering/config.yaml should set `docs_root: wiki` so ce-compound writes into the wiki")
    hooks_path = (git("config", "--get", "core.hooksPath") or "").strip()
    if hooks_path != ".githooks":
        notes.append("git pre-commit wiki check is not enabled (optional): git config core.hooksPath .githooks")
    errors, warnings = run_lint()
    if errors:
        problems.append(f"wiki lint: {len(errors)} error(s); run `python wiki/_tools/wiki.py lint`")
    if warnings:
        notes.append(f"wiki lint: {len(warnings)} warning(s)")
    return problems, notes


def cmd_doctor(args):
    problems, notes = doctor_findings()
    for message in problems:
        print(f"FAIL  {message}")
    for message in notes:
        print(f"note  {message}")
    print("wiki setup OK" if not problems else f"{len(problems)} problem(s)")
    return 1 if problems else 0


def frontmatter_fields(path):
    try:
        text = path.read_text(encoding="utf-8")
    except OSError:
        return {}
    match = re.match(r"---\r?\n(.*?)\r?\n---", text, re.S)
    if not match:
        return {}
    return dict(re.findall(r"^([A-Za-z_-]+):\s*(.*)$", match.group(1), re.M))


def run_hook(event, payload):
    env = dict(os.environ, CLAUDE_PROJECT_DIR=str(ROOT))
    result = subprocess.run([sys.executable, str(Path(__file__).resolve()), "hook", event],
                            input=json.dumps(payload).encode("utf-8"), capture_output=True, env=env, cwd=str(ROOT), timeout=120)
    out = result.stdout.decode("utf-8", errors="replace").strip()
    try:
        return json.loads(out) if out else {}
    except ValueError:
        return {"raw": out}


def hook_checks():
    session = f"onboard-{os.getpid()}-{int(time.time())}"
    runtime = ROOT.joinpath(*CODE_ROOT.split("/"), "Scripts", "Runtime") if CODE_ROOT else ROOT / "Scripts" / "Runtime"
    code_file = next((p for p in sorted(runtime.rglob("*.cs"))), None) if runtime.is_dir() else None
    results = []
    try:
        start = run_hook("session-start", {"session_id": session, "source": "startup", "cwd": str(ROOT)})
        context = (start.get("hookSpecificOutput") or {}).get("additionalContext", "")
        results.append(("SessionStart injects the wiki briefing", "wiki/" in context))
        for target, label in ((WIKI / "index.md", "index.md"), (WIKI / "raw" / "README.md", "an existing wiki/raw file")):
            deny = run_hook("pre-edit", {"session_id": session, "tool_name": "Edit", "tool_input": {"file_path": str(target)}})
            decision = (deny.get("hookSpecificOutput") or {}).get("permissionDecision")
            results.append((f"PreToolUse blocks edits to {label}", decision == "deny"))
        allow = run_hook("pre-edit", {"session_id": session, "tool_name": "Edit", "tool_input": {"file_path": str(ROOT / "README.md")}})
        results.append(("PreToolUse allows ordinary edits", not allow))
        if code_file:
            clean_stop = run_hook("stop", {"session_id": session, "stop_hook_active": False})
            results.append(("Stop lets an unchanged session finish", clean_stop.get("decision") != "block"))
            post = run_hook("post-edit", {"session_id": session, "tool_name": "Edit", "tool_input": {"file_path": str(code_file)}})
            reminder = (post.get("hookSpecificOutput") or {}).get("additionalContext", "")
            results.append(("PostToolUse names the pages (or the missing page) for an edited code file", reminder.startswith("Wiki:")))
            blocked = run_hook("stop", {"session_id": session, "stop_hook_active": False})
            results.append(("Stop blocks when documented code changed without its pages", blocked.get("decision") == "block"))
            sub_session = session + "-sub"
            run_hook("session-start", {"session_id": sub_session, "source": "startup", "cwd": str(ROOT)})
            sub = run_hook("subagent-stop", {"session_id": sub_session, "stop_hook_active": False})
            results.append(("SubagentStop runs and lets a clean subagent finish", sub.get("decision") != "block" and "raw" not in sub))
    except (OSError, subprocess.SubprocessError) as error:
        results.append((f"hooks could not run: {error}", False))
    finally:
        for name in (session, session + "-sub"):
            try:
                state_path(name).unlink()
            except OSError:
                pass
    return results


def cmd_onboard(args):
    fails, warns = [], []

    def report(ok, message, level="FAIL", fix=""):
        tag = "ok  " if ok else level
        print(f"  {tag}  {message}" + (f"\n        fix: {fix}" if (fix and not ok) else ""))
        if not ok:
            (fails if level == "FAIL" else warns).append(message)

    print("Environment")
    report(sys.version_info >= (3, 8), f"Python {sys.version.split()[0]} (3.8+ needed)", fix="install Python 3.8 or newer")
    python_on_path = shutil.which("python")
    python_is_3 = False
    if python_on_path:
        probe = subprocess.run([python_on_path, "-c", "import sys; print(sys.version_info[0])"], capture_output=True, text=True)
        python_is_3 = probe.stdout.strip() == "3"
    report(python_is_3, "`python` on PATH is Python 3 (the hooks call it by that name)",
           fix="Windows: install from python.org with 'Add to PATH'; macOS/Linux: ln -s \"$(which python3)\" /usr/local/bin/python")
    report(bool(shutil.which("git")), "git installed", fix="install git")
    report(git("rev-parse", "--show-toplevel") is not None, "running inside the repository", fix="run from the cloned repo")
    report(bool(shutil.which("claude")), "Claude Code CLI on PATH (the desktop app or IDE extension also works)", level="warn",
           fix="npm install -g @anthropic-ai/claude-code, or use the desktop app")
    version_file = ROOT.joinpath(*UNITY_DIR.split("/"), "ProjectSettings", "ProjectVersion.txt") if UNITY_DIR else None
    if version_file and version_file.exists():
        unity = re.search(r"m_EditorVersion:\s*(\S+)", version_file.read_text(encoding="utf-8"))
        print(f"  info  Unity editor needed for game work: {unity.group(1) if unity else 'see ProjectVersion.txt'}")

    print("Repository setup")
    problems, notes = doctor_findings()
    for message in problems:
        report(False, message)
    if not problems:
        report(True, "hooks, skills, agents, CLAUDE.md contract, compound-engineering config and wiki lint (doctor)")
    for agent in REQUIRED_AGENTS:
        fields = frontmatter_fields(ROOT / ".claude" / "agents" / f"{agent}.md")
        report(fields.get("name") == agent and bool(fields.get("model")), f"agent {agent} has name and model",
               fix=f"fix the frontmatter of .claude/agents/{agent}.md")
    for skill in REQUIRED_SKILLS:
        path = skill_file(skill)
        fields = frontmatter_fields(path) if path else {}
        report(fields.get("name") == skill and bool(fields.get("description")), f"skill {skill} has name and description",
               fix=f"fix the frontmatter of {path or skill + '/SKILL.md'}")
    ignored = git("check-ignore", "-q", "wiki/.obsidian/workspace.json") is not None
    report(ignored, "per-user Obsidian files are ignored by git", level="warn", fix="restore the Obsidian block in .gitignore")

    print("Hook behaviour (live test with a throwaway session)")
    for message, ok in hook_checks():
        report(ok, message)

    print("Optional")
    hooks_path = (git("config", "--get", "core.hooksPath") or "").strip()
    if args.enable_commit_hook and hooks_path != ".githooks":
        git("config", "core.hooksPath", ".githooks")
        hooks_path = (git("config", "--get", "core.hooksPath") or "").strip()
    report(hooks_path == ".githooks", "pre-commit wiki check enabled", level="warn",
           fix="python wiki/_tools/wiki.py onboard --enable-commit-hook")
    plugins = Path.home() / ".claude" / "plugins"
    has_ce = plugins.exists() and any("compound" in p.name.lower() for p in plugins.rglob("*") if p.is_dir())
    report(has_ce, "compound-engineering plugin installed for this user", level="warn",
           fix="install it from the Claude Code plugin marketplace (/plugin)")
    report((WIKI / ".obsidian" / "app.json").exists(), "Obsidian vault config present (open wiki/ as a vault)", level="warn")
    for message in notes:
        if "pre-commit" not in message:
            print(f"  note  {message}")

    print()
    if fails:
        print(f"NOT READY: {len(fails)} problem(s) above. Fix them and rerun.")
        return 1
    print("READY" + (f" ({len(warns)} optional item(s) not set up)" if warns else "") +
          ". Start Claude Code in the repo root, accept the project hooks, and check that the first reply mentions the wiki briefing.")
    return 0


def read_hook_input():
    try:
        data = sys.stdin.buffer.read().decode("utf-8", errors="replace")
        return json.loads(data) if data.strip() else {}
    except (ValueError, OSError):
        return {}


def emit(payload):
    print(json.dumps(payload, ensure_ascii=False))


def state_path(session_id):
    safe = re.sub(r"[^A-Za-z0-9_-]", "_", session_id or "no-session")
    folder = Path(tempfile.gettempdir()) / "claude-wiki-hooks"
    folder.mkdir(parents=True, exist_ok=True)
    return folder / f"{safe}.json"


def load_state(session_id):
    path = state_path(session_id)
    try:
        return json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return {}


def save_state(session_id, state):
    state_path(session_id).write_text(json.dumps(state), encoding="utf-8")


def mtime(rel):
    try:
        return (ROOT / rel).stat().st_mtime
    except OSError:
        return -1.0


def tool_path(data):
    tool_input = data.get("tool_input") or {}
    return tool_input.get("file_path") or tool_input.get("notebook_path") or tool_input.get("path")


def agent_key(data):
    return data.get("agent_id") or "main"


def hook_session_start(data):
    state = load_state(data.get("session_id"))
    if "head" not in state or data.get("source") in ("startup", "clear"):
        dirty = {path: mtime(path) for path in dirty_files()}
        state.update({"head": git_head(), "dirty": dirty, "edits": {}, "reminded": [], "acked": {}})
        save_state(data.get("session_id"), state)
    if not WIKI.exists():
        return
    pages = iter_pages()
    counts = type_counts(pages)
    parts = ", ".join(f"{v} {k}" for k, v in sorted(counts.items()))
    errors, _ = run_lint(orphans=False)
    stale = stale_pages(pages)
    lines = [
        f"Project knowledge base: wiki/ ({len(pages)} pages: {parts}). It is the shared memory of every agent in this repo.",
        "Before non-trivial work: read wiki/index.md, then the pages for the area "
        "(`python wiki/_tools/wiki.py pages-for <path>` maps code to pages; `... search <words>` finds pages).",
        "After changing behaviour, contracts, tunables or workflows: update the covering pages and append wiki/log.md "
        "(skills: wiki-sync, wiki-ingest, wiki-query, wiki-lint, write-docs, concept-design). "
        "Tell every subagent you spawn to do the same.",
        "Wiki health: " + ("lint OK" if not errors else f"{len(errors)} lint error(s), run `python wiki/_tools/wiki.py lint`"),
    ]
    if stale:
        names = ", ".join(p.repo_path for p, _ in stale[:6]) + (" ..." if len(stale) > 6 else "")
        lines.append(f"Possibly stale (sources changed after the page): {names}. Verify before trusting; refresh with wiki-sync.")
    pending = uningested_raw(pages)
    if pending:
        lines.append(f"Raw sources waiting for ingest: {', '.join(pending[:5])}. Use the wiki-ingest skill.")
    emit({"hookSpecificOutput": {"hookEventName": "SessionStart", "additionalContext": "\n".join(lines)}})


def hook_pre_edit(data):
    rel = repo_rel(tool_path(data))
    if rel is None:
        return
    if rel.lower() in GENERATED_PAGES:
        reason = (f"{rel} is generated. Edit page frontmatter (title, summary, sources) instead; "
                  "the hooks and `python wiki/_tools/wiki.py index` regenerate it.")
    elif rel.lower().startswith("wiki/raw/") and (ROOT / rel).exists():
        reason = ("wiki/raw/ holds immutable sources. Do not modify them; add a new file next to it, "
                  "and record interpretations in wiki/sources/ pages instead.")
    else:
        return
    emit({"hookSpecificOutput": {"hookEventName": "PreToolUse", "permissionDecision": "deny",
                                 "permissionDecisionReason": reason}})


def record_edit(state, key, kind, rel):
    edits = state.setdefault("edits", {}).setdefault(key, {"code": [], "wiki": []})
    if rel not in edits[kind]:
        edits[kind].append(rel)


def hook_post_edit(data):
    rel = repo_rel(tool_path(data))
    if rel is None or rel == "":
        return
    session = data.get("session_id")
    state = load_state(session)
    key = agent_key(data)
    if rel.startswith("wiki/"):
        if rel in GENERATED_PAGES:
            return
        record_edit(state, key, "wiki", rel)
        save_state(session, state)
        if not is_page_path(rel):
            return
        write_index()
        errors, warnings = run_lint(only={rel}, check_index=False, orphans=False)
        if errors:
            emit({"decision": "block",
                  "reason": "Wiki lint errors in the page you just wrote. Fix them now:\n" + "\n".join(errors[:15])})
        elif warnings:
            emit({"hookSpecificOutput": {"hookEventName": "PostToolUse",
                                         "additionalContext": "Wiki lint warnings:\n" + "\n".join(warnings[:10])}})
        return
    if rel.endswith(IGNORED_CHANGE_EXT):
        return
    record_edit(state, key, "code", rel)
    pages = iter_pages()
    if rel.startswith(CODE_ROOT + "/") and any(rel.lower().endswith(ext) for _, exts, _ in CODE_MAP_GROUPS for ext in exts):
        if write_code_map(pages):
            write_index()
    covering = pages_covering(rel, pages)
    reminded = state.setdefault("reminded", [])
    message = None
    fresh = [p for p in covering if p.repo_path not in reminded]
    if fresh:
        reminded.extend(p.repo_path for p in fresh)
        listed = "; ".join(f"{p.repo_path} ({p.title})" for p in fresh)
        message = (f"Wiki: {rel} is documented by {listed}. If this change alters behaviour, contracts, tunables, "
                   "invariants or workflows, update those pages and append wiki/log.md before you finish (skill wiki-sync).")
    elif not covering and rel.startswith(UNCOVERED_ROOTS) and rel.endswith(UNCOVERED_EXT) and rel not in reminded:
        reminded.append(rel)
        message = (f"Wiki: no page lists {rel} in its `sources`. If it belongs to an existing system, add it there; "
                   "if it is a new system or feature, create a page (skill write-docs).")
    save_state(session, state)
    if message:
        emit({"hookSpecificOutput": {"hookEventName": "PostToolUse", "additionalContext": message}})


def edited_by(state, key):
    edits = (state.get("edits") or {}).get(key) or {}
    return set(edits.get("code", [])) | set(edits.get("wiki", []))


def session_changes(state, keys=None):
    changed = set()
    for key, edits in (state.get("edits") or {}).items():
        if keys is None or key in keys:
            changed.update(edits.get("code", []))
            changed.update(edits.get("wiki", []))
    if keys is None and state.get("head"):
        start_dirty = state.get("dirty") or {}
        for path in dirty_files():
            if path not in start_dirty or abs(mtime(path) - start_dirty[path]) > 1e-6:
                changed.add(path)
        head = git_head()
        if head and head != state["head"]:
            changed.update((git("diff", "--name-only", state["head"], head) or "").split("\n"))
    return {c for c in changed if c and not c.endswith(IGNORED_CHANGE_EXT) and c not in GENERATED_PAGES}


def sync_findings(state, keys=None):
    changed = session_changes(state, keys)
    if keys is None:
        subagent_only = set()
        for key in (state.get("edits") or {}):
            if key != "main":
                subagent_only |= edited_by(state, key)
        changed -= subagent_only - edited_by(state, "main")
    acked = state.get("acked") or {}
    fresh = {c for c in changed if acked.get(c) != mtime(c)}
    wiki_changed = {c for c in changed if c.startswith("wiki/")}
    pages = iter_pages()
    unsynced, uncovered = {}, []
    for path in sorted(fresh):
        if path.startswith("wiki/") or path in ("CLAUDE.md", "CONCEPTS.md"):
            continue
        covering = pages_covering(path, pages)
        for page in covering:
            if page.repo_path not in wiki_changed:
                unsynced.setdefault(page.repo_path, []).append(path)
        if not covering and path.startswith(UNCOVERED_ROOTS) and path.endswith(UNCOVERED_EXT) and (ROOT / path).exists():
            uncovered.append(path)
    newest_page = max((mtime(c) for c in wiki_changed if is_page_path(c)), default=0.0)
    log_missing = newest_page > max(mtime("wiki/log.md"), state.get("log_acked", 0.0))
    return fresh, unsynced, uncovered, log_missing, newest_page


def hook_stop(data, subagent=False):
    session = data.get("session_id")
    state = load_state(session)
    if not WIKI.exists():
        return
    keys = {agent_key(data)} if subagent else None
    errors, _ = run_lint(orphans=False)
    fresh, unsynced, uncovered, log_missing, newest_page = sync_findings(state, keys)
    if data.get("stop_hook_active"):
        if errors:
            emit({"systemMessage": f"Wiki lint still reports {len(errors)} error(s): run `python wiki/_tools/wiki.py lint`."})
        return
    parts = []
    if errors:
        parts.append("Wiki lint errors (fix before finishing):\n" + "\n".join(f"- {e}" for e in errors[:15]))
    if unsynced:
        lines = [f"- {page} ← {', '.join(files[:4])}{' ...' if len(files) > 4 else ''}" for page, files in sorted(unsynced.items())]
        parts.append("Code documented by these wiki pages changed, but the pages did not:\n" + "\n".join(lines)
                     + "\nUpdate them if behaviour, contracts, tunables or workflows changed (skill wiki-sync). "
                       "If the change is doc-neutral, say so in one line and finish.")
    if uncovered:
        parts.append("New or changed code with no wiki page listing it in `sources`:\n"
                     + "\n".join(f"- {p}" for p in uncovered[:10]) + "\nAdd it to the owning page's `sources` or create a page.")
    if log_missing:
        parts.append("Wiki pages changed but wiki/log.md has no entry: "
                     "`python wiki/_tools/wiki.py log update \"<what changed>\" --pages <pages> --by <agent/model>`.")
    if not parts:
        return
    state.setdefault("acked", {}).update({path: mtime(path) for path in fresh})
    if log_missing:
        state["log_acked"] = newest_page
    save_state(session, state)
    emit({"decision": "block", "reason": "\n\n".join(parts)})


def cmd_hook(args):
    data = read_hook_input()
    handlers = {
        "session-start": hook_session_start,
        "pre-edit": hook_pre_edit,
        "post-edit": hook_post_edit,
        "stop": lambda d: hook_stop(d, subagent=False),
        "subagent-stop": lambda d: hook_stop(d, subagent=True),
    }
    try:
        handlers[args.event](data)
    except Exception as error:
        print(f"wiki hook {args.event} failed: {error}", file=sys.stderr)
    return 0


def main(argv=None):
    configure_stdio()
    parser = argparse.ArgumentParser(prog="wiki.py", description=f"{PROJECT} LLM-wiki tool")
    sub = parser.add_subparsers(dest="command", required=True)

    p = sub.add_parser("index", help="regenerate wiki/index.md from page frontmatter")
    p.add_argument("--check", action="store_true", help="exit 1 if index.md is out of date, do not write")
    p.set_defaults(func=cmd_index)

    p = sub.add_parser("lint", help="structural checks: frontmatter, links, sources, index, log, orphans")
    p.add_argument("paths", nargs="*", help="lint only these pages")
    p.add_argument("--stale", action="store_true", help="also report pages whose sources changed after them")
    p.add_argument("--strict", action="store_true", help="warnings fail too")
    p.add_argument("--fix", action="store_true", help="apply safe mechanical fixes (YAML quoting, index, code map) first")
    p.add_argument("--json", action="store_true")
    p.set_defaults(func=cmd_lint)

    p = sub.add_parser("check", help="lint + index check; used by the git pre-commit hook")
    p.set_defaults(func=cmd_check)

    p = sub.add_parser("stale", help="pages whose `sources` changed (git) after the page last changed")
    p.add_argument("--json", action="store_true")
    p.set_defaults(func=cmd_stale)

    p = sub.add_parser("search", help="ranked keyword search over titles, summaries, headings, bodies, sources")
    p.add_argument("query", nargs="+")
    p.add_argument("--limit", type=int, default=8)
    p.add_argument("--lines", action="store_true", help="show matching lines")
    p.set_defaults(func=cmd_search)

    p = sub.add_parser("pages-for", help="which wiki pages document a code path")
    p.add_argument("paths", nargs="+")
    p.set_defaults(func=cmd_pages_for)

    p = sub.add_parser("new", help="scaffold a page from the type template")
    p.add_argument("type", choices=sorted(set(TYPE_BY_DIR.values())))
    p.add_argument("slug")
    p.add_argument("--title", required=True)
    p.add_argument("--summary", default="")
    p.add_argument("--sources", nargs="*", default=[])
    p.add_argument("--tags", nargs="*", default=[])
    p.add_argument("--status", default="draft")
    p.set_defaults(func=cmd_new)

    p = sub.add_parser("log", help="append an entry to wiki/log.md")
    p.add_argument("op", help=", ".join(sorted(LOG_OPS)))
    p.add_argument("title")
    p.add_argument("--pages", nargs="*", default=[])
    p.add_argument("--sources", nargs="*", default=[])
    p.add_argument("--by", default="")
    p.add_argument("--note", default="")
    p.add_argument("--date", default="")
    p.set_defaults(func=cmd_log)

    p = sub.add_parser("stats", help="page counts, coverage, log size")
    p.set_defaults(func=cmd_stats)

    p = sub.add_parser("doctor", help="verify the whole wiki setup: hooks, skills, agents, CLAUDE.md, ce config, lint")
    p.set_defaults(func=cmd_doctor)

    p = sub.add_parser("onboard", help="check a machine end to end: environment, repo setup, live hook behaviour, optional tools")
    p.add_argument("--enable-commit-hook", action="store_true", help="also turn on the git pre-commit wiki check")
    p.set_defaults(func=cmd_onboard)

    p = sub.add_parser("hook", help="Claude Code hook entry point (reads hook JSON on stdin)")
    p.add_argument("event", choices=["session-start", "pre-edit", "post-edit", "stop", "subagent-stop"])
    p.set_defaults(func=cmd_hook)

    args = parser.parse_args(argv)
    return args.func(args)


if __name__ == "__main__":
    sys.exit(main())
