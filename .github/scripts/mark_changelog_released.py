"""Move the entries that a release shipped from [Unreleased] into a section for that release.

Usage: mark_changelog_released.py <CHANGELOG.md at the release tag> <CHANGELOG.md on main> <version heading>
Prints the new CHANGELOG.md. The shipped entries are the [Unreleased] entries at the tag,
so entries merged to main after the tag stay under [Unreleased].
"""

import sys
from collections import Counter

UNRELEASED_HEADING = "## [Unreleased]"


def split_at_unreleased(lines):
    start = lines.index(UNRELEASED_HEADING) + 1
    end = next((i for i in range(start, len(lines)) if lines[i].startswith("## ")), len(lines))
    return lines[:start], lines[start:end], lines[end:]


def group_by_category(lines):
    groups = [(None, [])]
    for line in lines:
        if line.startswith("### "):
            groups.append((line, []))
        elif line.strip():
            groups[-1][1].append(line)
    return groups


def render(groups):
    rendered = []
    for heading, entries in groups:
        if entries:
            rendered.append("")
            rendered.extend([heading, *entries] if heading else entries)
    return rendered


def remove_shipped(groups, shipped_entries):
    remaining_to_remove = Counter(shipped_entries)
    kept_groups = []
    for heading, entries in groups:
        kept = []
        for entry in entries:
            if remaining_to_remove[entry] > 0:
                remaining_to_remove[entry] -= 1
            else:
                kept.append(entry)
        kept_groups.append((heading, kept))
    return kept_groups


def mark_released(changelog_at_tag, changelog_on_main, version_heading):
    _, shipped_lines, _ = split_at_unreleased(changelog_at_tag.splitlines())
    head, unreleased_lines, older_releases = split_at_unreleased(changelog_on_main.splitlines())

    shipped = group_by_category(shipped_lines)
    shipped_entries = [entry for _, entries in shipped for entry in entries]
    unreleased = remove_shipped(group_by_category(unreleased_lines), shipped_entries)

    lines = head + render(unreleased) + ["", version_heading] + render(shipped) + [""] + older_releases
    return "\n".join(lines) + "\n"


if __name__ == "__main__":
    tag_path, main_path, heading = sys.argv[1:4]
    with open(tag_path, encoding="utf-8") as tag_file, open(main_path, encoding="utf-8") as main_file:
        sys.stdout.write(mark_released(tag_file.read(), main_file.read(), heading))
