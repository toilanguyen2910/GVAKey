# GVAKey macro packs

Macro packs are JSON files in `assets/macros/`. To import one, open **Typing → Macros → Import pack**, choose the JSON file, and review the added/duplicate counts.

Import adds only triggers that are not already present (case-insensitive); it does not replace or disable existing macros. Imported triggers must contain only ASCII letters (A-Z, a-z). Replacements are static text and are expanded when the trigger is followed by Space, Enter, or punctuation.

Included packs:

- `formal-email.json` — polite email phrases
- `administration.json` — appointments and public-office correspondence
- `nursing.json` — general handover/documentation phrases
- `it-support.json` — troubleshooting and support requests
- `academic.json` — coursework and academic correspondence

Packs use schema version 1:

```json
{
  "schemaVersion": 1,
  "name": "Example",
  "description": "Optional description",
  "macros": [
    {
      "trigger": "gvexample",
      "replacement": "Beispieltext",
      "caseSensitive": false,
      "enabled": true
    }
  ]
}
```

Triggers in the included packs start with `gv` to reduce accidental expansion of ordinary words. Review all imported text before using it, especially in medical, administrative, or professional contexts.
