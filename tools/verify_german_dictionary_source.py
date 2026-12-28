#!/usr/bin/env python3
"""Verify supplemental dictionary morphology against the pinned wordhoard CSV snapshot."""

import csv
import hashlib
import io
import json
import sys
from pathlib import Path


EXPECTED_GIT_BLOB_SHA = "3a7d9867158c1f009985aef28587d4930346986d"
SUPPLEMENT = Path(__file__).parents[1] / "src/GVAKey.Core/Data/german_nouns_wiktionary.json"


def git_blob_sha(data: bytes) -> str:
    header = f"blob {len(data)}\0".encode("ascii")
    return hashlib.sha1(header + data).hexdigest()


def main(source_path: Path) -> int:
    try:
        source_bytes = source_path.read_bytes()
        entries = json.loads(SUPPLEMENT.read_text(encoding="utf-8"))
    except (OSError, UnicodeError, ValueError) as error:
        print(f"Cannot load source or supplemental dictionary: {error}", file=sys.stderr)
        return 1

    actual_sha = git_blob_sha(source_bytes)
    if actual_sha != EXPECTED_GIT_BLOB_SHA:
        print(
            f"Wrong source snapshot: expected Git blob {EXPECTED_GIT_BLOB_SHA}, got {actual_sha}",
            file=sys.stderr,
        )
        return 1

    source_rows = {
        row["lemma"].casefold(): row
        for row in csv.DictReader(io.StringIO(source_bytes.decode("utf-8")))
    }
    errors: list[str] = []
    for entry in entries:
        word = entry["word"]
        row = source_rows.get(word.casefold())
        if row is None:
            errors.append(f"{word}: missing from source snapshot")
            continue

        plural_forms = [
            form.removesuffix(":nom.pl")
            for form in row["forms"].split(";")
            if form.endswith(":nom.pl")
        ]
        if row["pos"] != "NOUN":
            errors.append(f"{word}: source POS is {row['pos']}, not NOUN")
        if row["gender"] != entry["article"]:
            errors.append(f"{word}: source article is {row['gender']}, bundled article is {entry['article']}")
        if entry["plural"].removeprefix("die ") not in plural_forms:
            errors.append(f"{word}: bundled plural is not in source nominative plural forms")
        if row["cefr_estimate"] != entry["level"]:
            errors.append(f"{word}: source CEFR estimate is {row['cefr_estimate']}, bundled level is {entry['level']}")

    if errors:
        print("\n".join(errors), file=sys.stderr)
        return 1

    print(f"Verified {len(entries)} supplemental entries against {EXPECTED_GIT_BLOB_SHA}.")
    return 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        print("Usage: python tools/verify_german_dictionary_source.py path/to/samples/de.csv", file=sys.stderr)
        sys.exit(2)
    sys.exit(main(Path(sys.argv[1])))
