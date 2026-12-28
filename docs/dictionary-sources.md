# German dictionary data and provenance

The original `src/GVAKey.Core/Data/german_nouns.json` contains 918 entries. A separate 50-entry supplemental batch is in `src/GVAKey.Core/Data/german_nouns_wiktionary.json`; the combined offline dictionary contains 968 entries. Before a bulk expansion, each added batch must have a recorded source, a compatible redistribution license, and verifiable values for the fields GVAKey displays: German lemma, article, plural, Vietnamese and English glosses, example, and CEFR level.

## Supplemental batch attribution

The supplemental batch adapts the German lemma, gender, and plural data in [`natema/wordhoard` `samples/de.csv`](https://github.com/natema/wordhoard/blob/main/samples/de.csv), blob SHA `3a7d9867158c1f009985aef28587d4930346986d` (the source file is licensed CC BY-SA 4.0; see [wordhoard's data notice](https://github.com/natema/wordhoard/blob/main/NOTICE.md)). Wordhoard attributes its German noun morphology to German Wiktionary via [`gambolputty/german-nouns`](https://github.com/gambolputty/german-nouns), also CC BY-SA 4.0. GVAKey selected and adapted 50 records, wrote new Vietnamese/English glosses and example sentences, and retains the source's CEFR estimates as rough educational guidance. This supplemental resource is licensed CC BY-SA 4.0 and remains separate from the original dictionary file.

## Sources evaluated

- [Wiktionary](https://en.wiktionary.org/wiki/Wiktionary:Copyrights) publishes original entry text under CC BY-SA 4.0 (and GFDL). Its extracted German data can provide morphology and definitions, but a derivative dictionary requires attribution and share-alike licensing. Raw Kaikki/Wiktextract German dumps are large and do not by themselves provide all of GVAKey's Vietnamese gloss and CEFR fields.
- [wordhoard](https://github.com/natema/wordhoard) provides German noun gender, inflection and CEFR estimates in a 2,000-entry sample, but its dataset is CC BY-SA 4.0 and it does not supply Vietnamese/English glosses and examples in GVAKey's schema.
- [ACoLi PanLex data](https://github.com/acoli-repo/acoli-dicts/tree/master/stable/panlex) describes its aggregated PanLex data as CC0 1.0, but its translation pairs do not establish German gender, plural, CEFR level, or the exact provenance/license of every source dictionary.

Kaikki and PanLex are source candidates, not incorporated into the bundled dictionary. Do not combine further source data until the exact snapshot, license, attribution, and field-by-field quality checks are recorded.

## Validation

Run the schema and data-invariant checker from the repository root:

```sh
python tools/validate_german_dictionary.py
```

To reproduce the morphology/CEFR comparison, download the cited `samples/de.csv` snapshot and pass it to the pinned-source verifier:

```sh
python tools/verify_german_dictionary_source.py path/to/samples/de.csv
```

The verifier checks the source Git blob SHA, then compares every supplemental lemma's part of speech, article, plural, and CEFR estimate with that exact snapshot. The schema checker verifies required fields, unique lemmas, valid articles, plural-article formatting (or `-` for nouns without a plural), non-empty gloss/example fields, and supported CEFR labels. These checks do not prove that a translation or example is linguistically correct; those fields were written for this batch and still need human review.
