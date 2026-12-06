#!/usr/bin/env python3
"""
Import backlog.csv into a GitHub repo as issues and add them to a GitHub Project.

For each CSV row it:
  * creates labels (priority + epic) and milestones (Sprint 1, Sprint 2) if they don't exist yet
  * creates one issue: title "[TMS-01] Task", body with "Done when", due date and owner
  * assigns the owner's GitHub username (fill in USERS below)
  * adds the issue to your Project
  * sets the Project fields "Due date", "Priority", "Sprint" and "Epic" if your Project has them

Requirements: Python 3.8+ and the GitHub CLI (https://cli.github.com), logged in with project scope:
    gh auth login
    gh auth refresh -s project

Usage:
    python import_backlog.py --repo tharushi03/trade-management-system --dry-run   # preview only
    python import_backlog.py --repo tharushi03/trade-management-system            # really import
"""
import argparse
import csv
import json
import subprocess
import sys

# ---- EDIT THIS: team member name -> GitHub username ("" = leave unassigned) ----
USERS = {
    "Tharushi": "tharushi03",
    "Zeenath": "zeenathjiffry",
    "Deshani": "deshani111",
    "Chamal": "CCWizma99",
}

MILESTONES = {"Sprint 1": "2026-12-06", "Sprint 2": "2026-12-12"}
PRIORITY_COLORS = {"Must": "d73a4a", "Should": "fbca04", "Could": "c5def5"}
EPIC_COLOR = "0e8a16"

DRY = False


def gh(args, capture=True):
    """Run a gh command and return stdout. In dry-run mode, print instead of running write commands."""
    cmd = ["gh"] + args
    if DRY and args[0] in ("issue", "label") or (DRY and args[:2] in (["project", "item-add"], ["project", "item-edit"])):
        print("  [dry-run]", " ".join(cmd))
        return ""
    result = subprocess.run(cmd, capture_output=capture, text=True)
    if result.returncode != 0:
        raise RuntimeError(f"gh {' '.join(args)} failed:\n{result.stderr}")
    return result.stdout.strip()


def slug(text):
    return text.lower().replace("/", "-").replace(" ", "-")


def ensure_labels(repo, rows):
    for p, color in PRIORITY_COLORS.items():
        gh(["label", "create", f"priority:{slug(p)}", "--color", color, "--force", "-R", repo])
    for epic in sorted({r["Epic"] for r in rows}):
        gh(["label", "create", f"epic:{slug(epic)}", "--color", EPIC_COLOR, "--force", "-R", repo])


def ensure_milestones(repo):
    existing = json.loads(gh(["api", f"repos/{repo}/milestones?state=all&per_page=100"]) or "[]")
    names = {m["title"] for m in existing}
    for title, due in MILESTONES.items():
        if title in names:
            continue
        if DRY:
            print(f"  [dry-run] create milestone {title} (due {due})")
            continue
        gh(["api", f"repos/{repo}/milestones", "-f", f"title={title}", "-f", f"due_on={due}T23:59:59Z"])


def project_fields(owner, number):
    """Return (project_id, {field name: field dict}) for the Project."""
    proj = json.loads(gh(["project", "view", str(number), "--owner", owner, "--format", "json"]))
    fields = json.loads(gh(["project", "field-list", str(number), "--owner", owner, "--format", "json", "--limit", "100"]))
    return proj["id"], {f["name"]: f for f in fields["fields"]}


def set_field(project_id, item_id, field, value):
    """Set a Project field on an item. Supports date and single-select fields."""
    if not field or not value:
        return
    base = ["project", "item-edit", "--id", item_id, "--project-id", project_id, "--field-id", field["id"]]
    if field.get("type") == "ProjectV2SingleSelectField":
        option = next((o for o in field.get("options", []) if o["name"].lower() == value.lower()), None)
        if option:
            gh(base + ["--single-select-option-id", option["id"]])
        else:
            print(f"    (field '{field['name']}' has no option '{value}', skipped)")
    elif "Date" in field.get("type", "") or field["name"].lower() in ("due date", "due"):
        gh(base + ["--date", value])
    else:
        gh(base + ["--text", value])


def main():
    global DRY
    ap = argparse.ArgumentParser()
    ap.add_argument("--repo", required=True, help="owner/repo where issues are created")
    ap.add_argument("--project-owner", default="tharushi03")
    ap.add_argument("--project-number", type=int, default=1)
    ap.add_argument("--csv", default="backlog.csv")
    ap.add_argument("--dry-run", action="store_true")
    a = ap.parse_args()
    DRY = a.dry_run

    with open(a.csv, newline="", encoding="utf-8") as f:
        rows = [r for r in csv.DictReader(f) if r.get("ID", "").startswith("TMS-")]
    print(f"{len(rows)} backlog items found in {a.csv}")

    print("Labels…")
    ensure_labels(a.repo, rows)
    print("Milestones…")
    ensure_milestones(a.repo)
    print("Project fields…")
    project_id, fields = project_fields(a.project_owner, a.project_number)
    due_field = fields.get("Due date") or fields.get("Due")
    print("  found fields:", ", ".join(fields))

    for r in rows:
        title = f"[{r['ID']}] {r['Task']}"
        body = (
            f"**Owner:** {r['Owner']}  \n**Due:** {r['Due'] or 'not set'}  \n"
            f"**Sprint:** {r['Sprint']}  \n**Epic:** {r['Epic']}  \n**Priority:** {r['Priority']}\n\n"
            f"### Done when\n- [ ] {r['Done when']}\n"
        )
        args = ["issue", "create", "-R", a.repo, "--title", title, "--body", body,
                "--label", f"priority:{slug(r['Priority'])}", "--label", f"epic:{slug(r['Epic'])}"]
        if r["Sprint"] in MILESTONES:
            args += ["--milestone", r["Sprint"]]
        owners = USERS.values() if r["Owner"] == "All" else [USERS.get(r["Owner"], "")]
        for user in filter(None, owners):
            args += ["--assignee", user]

        print(f"- {title}")
        url = gh(args)
        if DRY:
            continue
        item = json.loads(gh(["project", "item-add", str(a.project_number), "--owner", a.project_owner,
                              "--url", url, "--format", "json"]))
        set_field(project_id, item["id"], due_field, r["Due"])
        for name in ("Priority", "Sprint", "Epic"):
            set_field(project_id, item["id"], fields.get(name), r[name])

    print("Done." if not DRY else "Dry run finished: nothing was created.")


if __name__ == "__main__":
    try:
        main()
    except RuntimeError as e:
        sys.exit(str(e))
