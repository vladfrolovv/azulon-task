"""Analytics event taxonomy: the spec in taxonomy.json and its Google Sheet mirror.

  validate  check the spec (names, types, enums, limits), the wiki catalogue, the generated constants and the Track calls
  wiki      regenerate the event catalogue block in wiki/reference/analytics-events.md
  code      regenerate AnalyticsEvents.cs, AnalyticsParams.cs and AnalyticsUserProps.cs
  push      rebuild the Events and User_Prop tabs from the spec (the QA column is kept), then verify
  verify    fetch both tabs and compare them with the spec, cell by cell
  pull      print the live Events tab as a list of events with their own properties
  xlsx      write both tabs to an Excel workbook in the sheet layout (default analytics/taxonomy.xlsx; needs openpyxl)

Run it from anywhere inside a game repo: the spec is <repo>/analytics/taxonomy.json, or pass --spec <path> first.
Per-game settings live in the spec's "settings" block (code folder, C# namespace, wiki page, credentials file and its
sheet keys, Track kinds per category); see the vault skill analytics-taxonomy. Credentials come from a file outside
the repository (default ../.env/google-sheets.env). Nothing here prints them.
"""
import json
import os
import pathlib
import re
import subprocess
import sys
import urllib.error
import urllib.parse
import urllib.request

def repo_root():
    try:
        out = subprocess.run(["git", "rev-parse", "--show-toplevel"], capture_output=True, text=True, check=True).stdout.strip()
        return pathlib.Path(out)
    except (OSError, subprocess.CalledProcessError):
        return pathlib.Path.cwd()


ARGS = sys.argv[1:]
if len(ARGS) >= 2 and ARGS[0] == "--spec":
    SPEC_PATH = pathlib.Path(ARGS[1]).resolve()
    ARGS = ARGS[2:]
    ROOT = SPEC_PATH.parent.parent
else:
    ROOT = repo_root()
    SPEC_PATH = ROOT / "analytics" / "taxonomy.json"
try:
    SETTINGS = json.loads(SPEC_PATH.read_text(encoding="utf-8")).get("settings", {})
except (OSError, ValueError):
    SETTINGS = {}
WIKI_PAGE = ROOT / SETTINGS.get("wiki_page", "wiki/reference/analytics-events.md")
CODE_DIR = ROOT / SETTINGS["code_dir"] if SETTINGS.get("code_dir") else None
NAMESPACE = SETTINGS.get("namespace", "Game.Analytics")
ENV_PATH = pathlib.Path(os.environ.get("SHEETS_ENV") or (ROOT / SETTINGS.get("env_file", "../.env/google-sheets.env"))).resolve()
SHEET_ID_KEY = SETTINGS.get("sheet_id_key", "TAXONOMY_SHEET_ID")
SHEET_GID_KEY = SETTINGS.get("sheet_gid_key", "TAXONOMY_SHEET_GID")
XLSX_PATH = ROOT / SETTINGS.get("xlsx", "analytics/taxonomy.xlsx")
API = "https://sheets.googleapis.com/v4/spreadsheets/"

QA = "QA"
EVENTS_TAB = "Events"
EVENT_HEADER = [QA, "Event Category", "Event Name", "Event Description", "Event Property", "Property Type", "Sample Values",
                "Property Description", "Start Ver."]
EVENT_WIDTHS = [69, 125, 214, 225, 181, 97, 127, 787, 61]
EVENT_MERGED = ["Event Category", "Event Name", "Event Description"]
EVENT_KEY = ("Event Name", "Event Property")
EVENT_DROPDOWN = "Sample Values"
EVENT_WRAPPED = ["Event Description"]

USER_TAB = "User_Prop"
USER_HEADER = [QA, "User Property", "Property Value", "Sample Values", "When to change", "Property Description"]
USER_WIDTHS = [60, 203, 292, 184, 288, 569]
USER_KEY = ("User Property",)
USER_DROPDOWN = "Property Value"
USER_BOLD = ["User Property"]

EVENT_TYPES = ["string", "int", "float", "bool", "timestamp"]
USER_TYPES = ["bool", "string", "int", "float", "array", "datetime", "date"]
STATUSES = ["proposed", "implemented", "live", "deprecated"]
SENT = ("implemented", "live")
WHITE = {"red": 1.0, "green": 1.0, "blue": 1.0}
COLOURS = {
    "proposed": {"red": 1.0, "green": 0.6, "blue": 0.0},
    "implemented": WHITE,
    "live": WHITE,
    "deprecated": {"red": 0.8, "green": 0.8, "blue": 0.8},
}
FONT = "Arial"
FONT_SIZE = 10
ROW_HEIGHT = 21

CAMEL = re.compile(r"^[a-z][a-zA-Z0-9]*$")
SNAKE = re.compile(r"^[a-z][a-z0-9_]*$")
VALUE = re.compile(r"^[A-Za-z][A-Za-z0-9]*$")
VERSION_SHAPE = re.compile(r"^\d+\.\d+(\.\d+)?$")
MAX_EVENT_NAME = 40
MAX_PROPERTY_NAME = 40
MAX_USER_PROPERTY_NAME = 24
MAX_EVENT_PARAMETERS = 25
MAX_USER_PROPERTIES = 25
MAX_EVENT_DESCRIPTION = 120
MAX_PROPERTY_DESCRIPTION = 100
UNITLESS = re.compile(r"^(seconds|milliseconds)|(Time|Duration|Elapsed|Wait|Seconds)$")
BOOL_CAMEL = re.compile(r"^(is|was|has|can)[A-Z]|[a-z](Is|Was|Has|Can)[A-Z]")
BOOL_SNAKE = re.compile(r"^(is|was|has|can)_")
MAX_STRING_VALUE = 100
MAX_VERSION_LENGTH = 8
BLOCK_START, BLOCK_END = "<!-- events:start -->", "<!-- events:end -->"


def load_spec():
    return json.loads(SPEC_PATH.read_text(encoding="utf-8"))


def context_of(spec, event):
    return spec["contexts"].get(event["category"], [])


def all_properties(spec, event):
    return context_of(spec, event) + event["properties"]


def property_errors(key, prop, types, name_shape, name_limit):
    errors = []
    name = prop.get("name", "")
    if not name_shape.match(name):
        errors.append(f"{key}: property name has the wrong case")
    if len(name) > name_limit:
        errors.append(f"{key}: property name is longer than {name_limit}")
    if prop.get("type") not in types:
        errors.append(f"{key}: type must be one of {types}")
    sample = prop.get("sample", "")
    if not isinstance(sample, str) or len(sample) > MAX_STRING_VALUE:
        errors.append(f"{key}: sample must be a string of at most {MAX_STRING_VALUE} characters")
    if not prop.get("description", "").strip():
        errors.append(f"{key}: description is empty")
    if len(prop.get("description", "")) > MAX_PROPERTY_DESCRIPTION:
        errors.append(f"{key}: description is longer than {MAX_PROPERTY_DESCRIPTION} characters")
    if name_shape is CAMEL and UNITLESS.search(name):
        errors.append(f"{key}: a duration name ends with its unit, S or Ms")
    if prop.get("type") == "bool" and not (BOOL_CAMEL if name_shape is CAMEL else BOOL_SNAKE).search(name):
        errors.append(f"{key}: a bool name says is, was, has or can")
    values = prop.get("values")
    if values is not None:
        if prop.get("type") != "string":
            errors.append(f"{key}: only string properties can list values")
        if not values or len(values) != len(set(values)):
            errors.append(f"{key}: values must be a non-empty list without repeats")
        if sample not in values:
            errors.append(f"{key}: sample '{sample}' is not one of the values")
        errors += [f"{key}: value '{value}' is not a plain identifier" for value in values if not VALUE.match(value)]
    elif prop.get("type") == "bool" and sample not in ("true", "false"):
        errors.append(f"{key}: a bool sample is true or false")
    elif prop.get("type") == "int" and sample and not re.match(r"^-?\d+$", sample):
        errors.append(f"{key}: sample '{sample}' is not an integer")
    elif prop.get("type") == "float" and sample and not re.match(r"^-?\d+(\.\d+)?$", sample):
        errors.append(f"{key}: sample '{sample}' is not a number")
    return errors


def validate(spec):
    errors = []
    events = spec.get("events", [])
    names = [event.get("name", "") for event in events]
    for name in sorted({name for name in names if names.count(name) > 1}):
        errors.append(f"{name}: event name is used more than once")
    for category, props in spec["contexts"].items():
        if category not in spec["categories"]:
            errors.append(f"contexts.{category}: no such category")
        for prop in props:
            errors += property_errors(f"contexts.{category}.{prop.get('name', '?')}", prop, EVENT_TYPES, CAMEL, MAX_PROPERTY_NAME)
    for event in events:
        name = event.get("name", "?")
        if not CAMEL.match(name):
            errors.append(f"{name}: event name is not camelCase")
        if len(name) > MAX_EVENT_NAME:
            errors.append(f"{name}: event name is longer than {MAX_EVENT_NAME}")
        if event.get("category") not in spec["categories"]:
            errors.append(f"{name}: category '{event.get('category')}' is not in categories")
        if event.get("status") not in STATUSES:
            errors.append(f"{name}: status must be one of {STATUSES}")
        if not VERSION_SHAPE.match(event.get("since", "")):
            errors.append(f"{name}: since must look like 0.1 or 0.1.0")
        if not event.get("description", "").strip():
            errors.append(f"{name}: description is empty")
        if len(event.get("description", "")) > MAX_EVENT_DESCRIPTION:
            errors.append(f"{name}: description is longer than {MAX_EVENT_DESCRIPTION} characters")
        shared = {prop["name"] for prop in context_of(spec, event)}
        total = len(all_properties(spec, event))
        if total > MAX_EVENT_PARAMETERS:
            errors.append(f"{name}: {total} properties with the context, the limit is {MAX_EVENT_PARAMETERS}")
        seen = set()
        for prop in event.get("properties", []):
            key = f"{name}.{prop.get('name', '?')}"
            if prop.get("name") in seen:
                errors.append(f"{key}: property name is used twice in the event")
            if prop.get("name") in shared:
                errors.append(f"{key}: repeats a context property")
            seen.add(prop.get("name"))
            errors += property_errors(key, prop, EVENT_TYPES, CAMEL, MAX_PROPERTY_NAME)
    user_names = [prop.get("name", "") for prop in spec.get("user_properties", [])]
    if len(user_names) > MAX_USER_PROPERTIES:
        errors.append(f"{len(user_names)} user properties, the limit is {MAX_USER_PROPERTIES}")
    for prop in spec.get("user_properties", []):
        key = f"user_properties.{prop.get('name', '?')}"
        if user_names.count(prop.get("name")) > 1:
            errors.append(f"{key}: used more than once")
        if prop.get("status") not in STATUSES:
            errors.append(f"{key}: status must be one of {STATUSES}")
        if not prop.get("when", "").strip():
            errors.append(f"{key}: 'when' is empty")
        errors += property_errors(key, prop, USER_TYPES, SNAKE, MAX_USER_PROPERTY_NAME)
    if not WIKI_PAGE.exists():
        errors.append(f"{WIKI_PAGE.relative_to(ROOT).as_posix()} is missing")
    elif catalogue_block(spec) not in WIKI_PAGE.read_text(encoding="utf-8"):
        errors.append("the wiki catalogue is out of date: run taxonomy.py wiki")
    for file_name, text in (code_files(spec) if CODE_DIR else {}).items():
        path = CODE_DIR / file_name
        if not path.exists() or path.read_text(encoding="utf-8") != text:
            errors.append(f"{file_name} is out of date: run taxonomy.py code")
    return errors + code_errors(spec)


def pascal(name):
    if "_" in name:
        return "".join(part.capitalize() for part in name.split("_"))
    return name[0].upper() + name[1:]


def constants_class(class_name, names):
    lines = [f"namespace {NAMESPACE}", "{", f"    public static class {class_name}", "    {", ""]
    lines += [f'        public const string {pascal(name)} = "{name}";' for name in names]
    lines += ["", "    }", "}", ""]
    return "\n".join(lines)


def code_files(spec):
    events = [event["name"] for event in spec["events"]]
    shared = [prop for props in spec["contexts"].values() for prop in props]
    params = sorted({prop["name"] for prop in shared} | {prop["name"] for event in spec["events"] for prop in event["properties"]})
    user = [prop["name"] for prop in spec["user_properties"]]
    return {"AnalyticsEvents.cs": constants_class("AnalyticsEvents", events),
            "AnalyticsParams.cs": constants_class("AnalyticsParams", params),
            "AnalyticsUserProps.cs": constants_class("AnalyticsUserProps", user)}


def write_code(spec):
    if CODE_DIR is None:
        raise SystemExit("settings.code_dir is not set in taxonomy.json")
    CODE_DIR.mkdir(parents=True, exist_ok=True)
    for file_name, text in code_files(spec).items():
        (CODE_DIR / file_name).write_text(text, encoding="utf-8", newline="\n")
        print(f"wrote {file_name}")


TRACK_KIND = SETTINGS.get("track_kinds", {})
SHARED_OWNER = SETTINGS.get("context_blocks", {})
TRACK_CALL = re.compile(r"Track(" + "|".join(map(re.escape, TRACK_KIND.values())) + r")?\(AnalyticsEvents\.(\w+)(.*?)\);", re.DOTALL)
PAYLOAD_KEY = re.compile(r"\{ AnalyticsParams\.(\w+),")
SHARED_BLOCK = re.compile(r"void Add(" + "|".join(map(re.escape, SHARED_OWNER)) + r")\(.*?\n        \}", re.DOTALL) if SHARED_OWNER else None
SHARED_KEY = re.compile(r"payload\[AnalyticsParams\.(\w+)\]")
USER_KEY_CALL = re.compile(r"SetUserProperty\(AnalyticsUserProps\.(\w+)")


def differ(what, wanted, found):
    return f"{what}: code and spec differ, only in spec {sorted(wanted - found)}, only in code {sorted(found - wanted)}"


def code_errors(spec):
    errors = []
    if CODE_DIR is None:
        return errors
    source = "\n".join(path.read_text(encoding="utf-8") for path in sorted(CODE_DIR.glob("*.cs")))
    calls = {}
    for kind, name, body in TRACK_CALL.findall(source):
        calls.setdefault(name, []).append((kind, set(PAYLOAD_KEY.findall(body))))
    for event in spec["events"]:
        name = event["name"]
        wanted = {pascal(prop["name"]) for prop in event["properties"]}
        sent = calls.get(pascal(name), [])
        if event["status"] in SENT and not sent:
            errors.append(f"{name}: status is '{event['status']}' but no Track call sends it")
        if event["status"] == "proposed" and sent:
            errors.append(f"{name}: the code sends it, status must be 'implemented'")
        for kind, found in sent:
            if kind != TRACK_KIND.get(event["category"], ""):
                errors.append(f"{name}: sent with Track{kind}, category '{event['category']}' needs Track{TRACK_KIND.get(event['category'], '')}")
            if found != wanted:
                errors.append(differ(name, wanted, found))
    blocks = {match.group(1): set(SHARED_KEY.findall(match.group(0))) for match in SHARED_BLOCK.finditer(source)} if SHARED_BLOCK else {}
    for block, owner in SHARED_OWNER.items():
        wanted = {pascal(prop["name"]) for prop in spec["contexts"].get(owner, [])}
        if blocks.get(block, set()) != wanted:
            errors.append(differ(f"Add{block}", wanted, blocks.get(block, set())))
    wanted_user = {pascal(prop["name"]) for prop in spec["user_properties"] if prop["status"] in SENT}
    found_user = set(USER_KEY_CALL.findall(source))
    if found_user != wanted_user:
        errors.append(differ("user properties", wanted_user, found_user))
    return errors


def catalogue_block(spec):
    lines = [BLOCK_START]
    for category in spec["categories"]:
        events = [event for event in spec["events"] if event["category"] == category]
        if not events:
            continue
        context = ", ".join(f"`{prop['name']}`" for prop in spec["contexts"].get(category, []))
        lines += ["", f"### {category}", ""]
        lines += [f"Every event also carries the `{category}` context: {context}.", ""] if context else []
        lines += ["| Event | Status | Own properties |", "| --- | --- | --- |"]
        for event in events:
            own = ", ".join(f"`{prop['name']}`" for prop in event["properties"])
            lines.append(f"| `{event['name']}` | {event['status']} | {own} |")
    lines += ["", "### user properties", "", "| Property | Type | Status |", "| --- | --- | --- |"]
    lines += [f"| `{prop['name']}` | {prop['type']} | {prop['status']} |" for prop in spec["user_properties"]]
    lines += ["", BLOCK_END]
    return "\n".join(lines)


def write_wiki(spec):
    text = WIKI_PAGE.read_text(encoding="utf-8")
    start, end = text.find(BLOCK_START), text.find(BLOCK_END)
    if start < 0 or end < 0:
        raise SystemExit(f"{WIKI_PAGE.name} has no {BLOCK_START} ... {BLOCK_END} block")
    WIKI_PAGE.write_text(text[:start] + catalogue_block(spec) + text[end + len(BLOCK_END):], encoding="utf-8", newline="\n")
    print(f"wrote the catalogue of {len(spec['events'])} events to {WIKI_PAGE.relative_to(ROOT).as_posix()}")


def event_rows(spec):
    rows = []
    for event in spec["events"]:
        props = all_properties(spec, event) or [{"name": "", "type": "", "sample": "", "description": ""}]
        for index, prop in enumerate(props):
            first = index == 0
            rows.append({
                "key": (event["name"], prop["name"]), "status": event["status"], "values": prop.get("values"),
                "first": first, "span": len(props),
                "cells": {
                    "Event Category": event["category"] if first else "",
                    "Event Name": event["name"] if first else "",
                    "Event Description": event["description"] if first else "",
                    "Event Property": prop["name"], "Property Type": prop["type"], "Sample Values": prop["sample"],
                    "Property Description": prop["description"], "Start Ver.": prop.get("since", event["since"]),
                },
            })
    return rows


def user_rows(spec):
    return [{
        "key": (prop["name"],), "status": prop["status"], "values": USER_TYPES, "first": True, "span": 1,
        "cells": {"User Property": prop["name"], "Property Value": prop["type"], "Sample Values": prop["sample"],
                  "When to change": prop["when"], "Property Description": prop["description"]},
    } for prop in spec["user_properties"]]


class Layout:
    def __init__(self, title, header, widths, key, dropdown, merged=(), wrapped=(), bold=()):
        self.title, self.header, self.widths, self.key, self.dropdown = title, header, widths, key, dropdown
        self.merged, self.wrapped, self.bold = list(merged), list(wrapped), list(bold)
        self.managed = [name for name in header if name != QA]


EVENTS = Layout(EVENTS_TAB, EVENT_HEADER, EVENT_WIDTHS, EVENT_KEY, EVENT_DROPDOWN, EVENT_MERGED, EVENT_WRAPPED)
USERS = Layout(USER_TAB, USER_HEADER, USER_WIDTHS, USER_KEY, USER_DROPDOWN, bold=USER_BOLD)


def read_env():
    if not ENV_PATH.exists():
        raise SystemExit(f"credentials file not found: {ENV_PATH}")
    text = ENV_PATH.read_text(encoding="utf-8")
    return {key: value.strip() for key, value in re.findall(r"(?m)^([A-Z_]+)=(.*)$", text)}


def request(url, body=None, token=None, form=False):
    headers, data = {}, None
    if token:
        headers["Authorization"] = "Bearer " + token
    if body is not None:
        data = urllib.parse.urlencode(body).encode() if form else json.dumps(body).encode()
        if not form:
            headers["Content-Type"] = "application/json"
    try:
        with urllib.request.urlopen(urllib.request.Request(url, data=data, headers=headers), timeout=60) as response:
            return json.load(response)
    except urllib.error.HTTPError as error:
        detail = error.read().decode("utf-8", "replace")[:400]
        if "invalid_grant" in detail:
            raise SystemExit("the refresh token has expired: run python oauth_consent.py in the .env folder")
        raise SystemExit(f"HTTP {error.code} from {url.split('?')[0]}: {detail}")


class Book:
    def __init__(self):
        env = read_env()
        self.spreadsheet = env.get(SHEET_ID_KEY, "")
        self.events_gid = int(env.get(SHEET_GID_KEY) or -1)
        if not self.spreadsheet or self.events_gid < 0:
            raise SystemExit(f"{SHEET_ID_KEY} / {SHEET_GID_KEY} are not set in {ENV_PATH.name}")
        self.token = request("https://oauth2.googleapis.com/token", {
            "client_id": env["GOOGLE_OAUTH_CLIENT_ID"], "client_secret": env["GOOGLE_OAUTH_CLIENT_SECRET"],
            "refresh_token": env["GOOGLE_REFRESH_TOKEN"], "grant_type": "refresh_token"}, form=True)["access_token"]

    def fetch(self):
        fields = ("sheets(properties(sheetId,title,gridProperties),merges,data.rowData.values("
                  "formattedValue,dataValidation.condition,effectiveFormat(backgroundColor,textFormat(bold,fontFamily,fontSize))))")
        data = request(f"{API}{self.spreadsheet}?includeGridData=true&fields={urllib.parse.quote(fields)}", token=self.token)
        return [Tab(sheet) for sheet in data["sheets"]]

    def tab(self, layout, create=False):
        tabs = self.fetch()
        if layout is EVENTS:
            found = next((tab for tab in tabs if tab.gid == self.events_gid), None)
            if found is None:
                raise SystemExit(f"no tab with gid {self.events_gid} in the spreadsheet")
            return found
        found = next((tab for tab in tabs if tab.title == layout.title), None)
        if found is None and create:
            self.batch([{"addSheet": {"properties": {"title": layout.title, "gridProperties": {"rowCount": 200, "columnCount": 10}}}}])
            return self.tab(layout)
        if found is None:
            raise SystemExit(f"no tab named '{layout.title}': run push first")
        return found

    def batch(self, requests):
        return request(f"{API}{self.spreadsheet}:batchUpdate", {"requests": requests}, token=self.token)


class Tab:
    def __init__(self, sheet):
        properties = sheet["properties"]
        self.gid, self.title = properties["sheetId"], properties["title"]
        self.row_count = properties["gridProperties"]["rowCount"]
        self.column_count = properties["gridProperties"]["columnCount"]
        self.merges = sheet.get("merges", [])
        self.grid = [row.get("values", []) for row in sheet["data"][0].get("rowData", [])]
        self.header = [cell.get("formattedValue", "") for cell in (self.grid[0] if self.grid else [])]
        while self.header and not self.header[-1]:
            self.header.pop()
        self.columns = {name: index for index, name in enumerate(self.header)}

    def cell(self, row, name):
        values = self.grid[row] if row < len(self.grid) else []
        index = self.columns.get(name, -1)
        return values[index] if 0 <= index < len(values) else {}

    def text(self, row, name):
        return self.cell(row, name).get("formattedValue", "")

    def data_rows(self):
        last = 0
        for index, values in enumerate(self.grid):
            if index > 0 and any(cell.get("formattedValue") for cell in values):
                last = index
        return last

    def area(self, start_row, end_row, start_column, end_column):
        return {"sheetId": self.gid, "startRowIndex": start_row, "endRowIndex": end_row,
                "startColumnIndex": start_column, "endColumnIndex": end_column}

    def kept_qa(self, layout):
        kept = {}
        if QA not in self.columns or any(name not in self.columns for name in layout.key):
            return kept
        carried = [""] * len(layout.key)
        for row in range(1, self.data_rows() + 1):
            key = []
            for index, name in enumerate(layout.key):
                value = self.text(row, name)
                if value or name not in layout.merged:
                    carried[index] = value
                key.append(carried[index])
            if self.text(row, QA):
                kept[tuple(key)] = self.text(row, QA)
        return kept


def colour_matches(actual, expected):
    return all(abs(actual.get(channel, 0.0) - expected[channel]) < 0.02 for channel in ("red", "green", "blue"))


def expected_merges(layout, rows):
    merges = set()
    for index, row in enumerate(rows):
        if row["first"] and row["span"] > 1:
            for name in layout.merged:
                column = layout.header.index(name)
                merges.add((index + 1, index + 1 + row["span"], column, column + 1))
    return merges


def text_format(bold):
    return {"fontFamily": FONT, "fontSize": FONT_SIZE, "bold": bold}


def push_tab(book, layout, rows):
    tab = book.tab(layout, create=True)
    kept = tab.kept_qa(layout)
    known = {row["key"] for row in rows}
    for key in sorted(key for key in kept if key not in known):
        print(f"warning: the QA mark of {'.'.join(key)} is dropped, the row is no longer in the spec: {kept[key]}")
    width = len(layout.header)
    needed = len(rows) + 1
    total = max(tab.row_count, needed + 20)
    requests = []
    if tab.row_count < total:
        requests.append({"appendDimension": {"sheetId": tab.gid, "dimension": "ROWS", "length": total - tab.row_count}})
    if tab.column_count < width:
        requests.append({"appendDimension": {"sheetId": tab.gid, "dimension": "COLUMNS", "length": width - tab.column_count}})
    columns = max(tab.column_count, width)
    requests.append({"updateSheetProperties": {"properties": {"sheetId": tab.gid, "title": layout.title, "gridProperties": {"frozenRowCount": 1}},
                                               "fields": "title,gridProperties.frozenRowCount"}})
    requests.append({"unmergeCells": {"range": tab.area(0, total, 0, columns)}})
    requests.append({"updateCells": {"range": tab.area(0, total, 0, columns), "fields": "userEnteredValue,userEnteredFormat,dataValidation"}})
    requests.append({"updateBorders": {"range": tab.area(0, total, 0, columns), **{side: {"style": "NONE"} for side in
                                       ("top", "bottom", "left", "right", "innerHorizontal", "innerVertical")}}})
    header = [{"userEnteredValue": {"stringValue": name},
               "userEnteredFormat": {"textFormat": text_format(True), "horizontalAlignment": "CENTER", "verticalAlignment": "TOP"}}
              for name in layout.header]
    body = [{"values": header}]
    for row in rows:
        cells = []
        for name in layout.header:
            value = kept.get(row["key"], "") if name == QA else row["cells"][name]
            cell = {"userEnteredFormat": {"textFormat": text_format(name in layout.bold),
                                          "wrapStrategy": "WRAP" if name in layout.wrapped else "OVERFLOW_CELL"}}
            if value != "":
                cell["userEnteredValue"] = {"stringValue": value}
            if name == layout.dropdown and row["values"]:
                cell["dataValidation"] = {"strict": True, "showCustomUi": True, "condition": {
                    "type": "ONE_OF_LIST", "values": [{"userEnteredValue": option} for option in row["values"]]}}
            cells.append(cell)
        body.append({"values": cells})
    requests.append({"updateCells": {"start": {"sheetId": tab.gid, "rowIndex": 0, "columnIndex": 0}, "rows": body,
                                     "fields": "userEnteredValue,userEnteredFormat,dataValidation"}})
    for start, end, column, _ in sorted(expected_merges(layout, rows)):
        requests.append({"mergeCells": {"range": tab.area(start, end, column, column + 1), "mergeType": "MERGE_ALL"}})
    index = 0
    while index < len(rows):
        span = rows[index]["span"]
        if rows[index]["status"] not in ("implemented", "live"):
            requests.append({"repeatCell": {"range": tab.area(index + 1, index + 1 + span, 1, width),
                                            "cell": {"userEnteredFormat": {"backgroundColor": COLOURS[rows[index]["status"]]}},
                                            "fields": "userEnteredFormat.backgroundColor"}})
        index += span
    for column, pixels in enumerate(layout.widths):
        requests.append({"updateDimensionProperties": {
            "range": {"sheetId": tab.gid, "dimension": "COLUMNS", "startIndex": column, "endIndex": column + 1},
            "properties": {"pixelSize": pixels}, "fields": "pixelSize"}})
    requests.append({"updateDimensionProperties": {
        "range": {"sheetId": tab.gid, "dimension": "ROWS", "startIndex": 0, "endIndex": total},
        "properties": {"pixelSize": ROW_HEIGHT}, "fields": "pixelSize"}})
    book.batch(requests)
    print(f"pushed {len(rows)} rows to tab '{layout.title}' ({len(requests)} requests)")


def verify_tab(book, layout, rows):
    tab = book.tab(layout)
    problems = []
    if tab.header != layout.header:
        return [f"tab '{tab.title}': header is {tab.header}, expected {layout.header}"]
    for index, row in enumerate(rows):
        number = index + 1
        where = f"{tab.title} row {number + 1} ({'.'.join(row['key'])})"
        for name in layout.managed:
            actual = tab.text(number, name)
            if actual != row["cells"][name]:
                problems.append(f"{where}, {name}: sheet has {actual[:60]!r}, spec has {row['cells'][name][:60]!r}")
            condition = tab.cell(number, name).get("dataValidation", {}).get("condition")
            wanted = row["values"] if name == layout.dropdown else None
            if wanted:
                listed = [value.get("userEnteredValue") for value in (condition or {}).get("values", [])]
                if not condition or condition.get("type") != "ONE_OF_LIST" or listed != wanted:
                    problems.append(f"{where}, {name}: dropdown is {listed}, spec has {wanted}")
            elif condition:
                problems.append(f"{where}, {name}: has a dropdown the spec does not ask for")
        version = row["cells"].get("Start Ver.", "")
        if len(tab.text(number, "Start Ver.")) > MAX_VERSION_LENGTH and version:
            problems.append(f"{where}: Start Ver. is long, the signature of a column-order bug")
        check = layout.managed[-1]
        cell_format = tab.cell(number, check).get("effectiveFormat", {})
        if not colour_matches(cell_format.get("backgroundColor", {}), COLOURS[row["status"]]):
            problems.append(f"{where}: background does not mark status '{row['status']}'")
        if cell_format.get("textFormat", {}).get("fontFamily") != FONT or cell_format.get("textFormat", {}).get("fontSize") != FONT_SIZE:
            problems.append(f"{where}: font is not {FONT} {FONT_SIZE}")
    if tab.data_rows() > len(rows):
        problems.append(f"tab '{tab.title}' has content down to row {tab.data_rows() + 1}, the spec ends at row {len(rows) + 1}")
    actual_merges = {(m["startRowIndex"], m["endRowIndex"], m["startColumnIndex"], m["endColumnIndex"]) for m in tab.merges}
    wanted_merges = expected_merges(layout, rows)
    for merge in sorted(wanted_merges - actual_merges):
        problems.append(f"tab '{tab.title}': missing merge rows {merge[0] + 1}-{merge[1]} in column {layout.header[merge[2]]}")
    for merge in sorted(actual_merges - wanted_merges):
        problems.append(f"tab '{tab.title}': unexpected merge rows {merge[0] + 1}-{merge[1]}, columns {merge[2]}-{merge[3]}")
    if not problems:
        dropdowns = sum(1 for row in rows if row["values"])
        print(f"verify: tab '{tab.title}' OK, {len(rows)} rows, {len(wanted_merges)} merges, {dropdowns} dropdowns")
    return problems


def push(spec):
    book = Book()
    push_tab(book, EVENTS, event_rows(spec))
    push_tab(book, USERS, user_rows(spec))
    return verify(spec, book)


def verify(spec, book=None):
    book = book or Book()
    problems = verify_tab(book, EVENTS, event_rows(spec)) + verify_tab(book, USERS, user_rows(spec))
    if problems:
        print(f"verify: {len(problems)} difference(s) between the sheet and the spec")
        for problem in problems[:60]:
            print("  " + problem)
        return 1
    print(f"verify: OK. {len(spec['events'])} events, {len(spec['user_properties'])} user properties")
    return 0


def pull(spec):
    tab = Book().tab(EVENTS)
    events = []
    for row in range(1, tab.data_rows() + 1):
        name = tab.text(row, "Event Name")
        if name:
            colour = tab.cell(row, "Property Type").get("effectiveFormat", {}).get("backgroundColor", {})
            status = "proposed" if colour_matches(colour, COLOURS["proposed"]) else "implemented"
            category = tab.text(row, "Event Category")
            events.append({"category": category, "name": name, "status": status, "since": tab.text(row, "Start Ver."),
                           "description": tab.text(row, "Event Description"), "properties": []})
        prop_name = tab.text(row, "Event Property")
        if not events or not prop_name:
            continue
        context = {prop["name"] for prop in spec["contexts"].get(events[-1]["category"], [])}
        if prop_name in context:
            continue
        prop = {"name": prop_name, "type": tab.text(row, "Property Type"), "sample": tab.text(row, "Sample Values")}
        condition = tab.cell(row, "Sample Values").get("dataValidation", {}).get("condition", {})
        if condition.get("type") == "ONE_OF_LIST":
            prop["values"] = [value.get("userEnteredValue") for value in condition.get("values", [])]
        prop["description"] = tab.text(row, "Property Description")
        events[-1]["properties"].append(prop)
    print(json.dumps(events, indent=2, ensure_ascii=False))
    return 0


def write_xlsx(spec, path):
    from openpyxl import Workbook
    from openpyxl.styles import Alignment, Font, PatternFill
    from openpyxl.utils import get_column_letter
    from openpyxl.worksheet.datavalidation import DataValidation

    def hex_colour(colour):
        return "".join(f"{round(colour[channel] * 255):02X}" for channel in ("red", "green", "blue"))

    book = Workbook()
    book.remove(book.active)
    for layout, rows in ((EVENTS, event_rows(spec)), (USERS, user_rows(spec))):
        sheet = book.create_sheet(layout.title)
        sheet.append(layout.header)
        for column, width in enumerate(layout.widths, start=1):
            sheet.column_dimensions[get_column_letter(column)].width = width / 7
            sheet.cell(1, column).font = Font(name=FONT, size=FONT_SIZE, bold=True)
        sheet.freeze_panes = "A2"
        for index, row in enumerate(rows, start=2):
            fill = PatternFill("solid", fgColor=hex_colour(COLOURS[row["status"]]))
            for column, name in enumerate(layout.header, start=1):
                cell = sheet.cell(index, column, "" if name == QA else row["cells"].get(name, ""))
                cell.font = Font(name=FONT, size=FONT_SIZE, bold=name in layout.bold)
                cell.alignment = Alignment(vertical="top", wrap_text=name in layout.wrapped)
                if name != QA:
                    cell.fill = fill
            values = row["values"]
            if values:
                listed = ",".join(values)
                if len(listed) <= 255:
                    rule = DataValidation(type="list", formula1=f'"{listed}"', allow_blank=True)
                    sheet.add_data_validation(rule)
                    rule.add(sheet.cell(index, layout.header.index(layout.dropdown) + 1))
        for top, bottom, left, _ in expected_merges(layout, rows):
            sheet.merge_cells(start_row=top + 1, end_row=bottom, start_column=left + 1, end_column=left + 1)
    book.save(path)
    print(f"wrote {path}: {len(spec['events'])} events, {len(spec['user_properties'])} user properties")
    return 0


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    command = ARGS[0] if ARGS else ""
    if command not in ("validate", "wiki", "code", "push", "verify", "pull", "xlsx"):
        print(__doc__, file=sys.stderr)
        return 64
    spec = load_spec()
    if command == "pull":
        return pull(spec)
    if command == "wiki":
        write_wiki(spec)
        return 0
    if command == "code":
        write_code(spec)
        return 0
    if command == "xlsx":
        return write_xlsx(spec, pathlib.Path(ARGS[1]) if len(ARGS) > 1 else XLSX_PATH)
    errors = validate(spec)
    if errors:
        print(f"validate: {len(errors)} error(s)")
        for error in errors:
            print("  " + error)
        return 1
    if command == "validate":
        rows = len(event_rows(spec))
        print(f"validate: OK. {len(spec['events'])} events, {rows} event rows, {len(spec['user_properties'])} user properties")
        return 0
    return push(spec) if command == "push" else verify(spec)


if __name__ == "__main__":
    sys.exit(main())
