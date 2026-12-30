---
paths:
  - "**/*.resx"
  - "**/*.axaml"
  - "**/*.md"
  - "src/SMTx.App/**/*.cs"
  - "src/SMTx.Map/**/*.cs"
---

# Language: how text is written

## English

- **British spelling**: colour, centre, grey, defence, licence (noun), polarised, mobilising. CCP's names keep CCP's spelling.
- **Sentence case** everywhere: "Colour scheme", not "Colour Scheme". Capitals only for names, such as Sovereignty Hub, Dotlan or Local.
- Address the player as "you". The app is "SMTx" or "the app", never "we". "They" for a character or pilot.
- Plain words, active voice, present tense. No exclamation marks, no "please", no "simply".
- Contractions are not used: "cannot", "does not".

## Labels and buttons

- As short as is still clear: one to three words, no full stop. Leave out what the place already says: "Sort by", not "Sort the list by".
- A button is a verb, with its object where that is not obvious: "Copy", "Clear route", "Add waypoint". No "the" or "a".
- An option that is on or off says what happens when it is on: "Hide routine messages". Never "Do not…".
- A heading or tab is a noun: "Jump bridges".

## Hints, messages and errors

- One sentence if possible. Say what it does or what to do, not how it works inside, and do not repeat the label.
- A single phrase or sentence has no full stop. Two sentences or more each have one.
- An empty list says that it is empty, or that filters hide everything. It never leaves open whether something is broken.
- An error says what failed, then the reason: "Sign in failed: {0}". Use "unavailable" for a service that does not answer, and "unknown" for a missing fact.
- Before something that cannot be undone, say so.

## Grammar and numbers

- Items of one list or menu have the same form: all verbs or all nouns.
- Put a count after a colon, "Jumps: {0}", so that it is right for one and for many, in every language.
- Never build a sentence from separate texts. Use one text with `{0}`, and keep all placeholders in every language.
- Units: "min", "h", "ly", "AU", "ISK", with a space after the number. "{0}j" only in tight rows.
- "…" (one character) for work in progress. Quotation marks are “ ”.

## Every language

- A change of meaning in `Strings.resx` is made in every `Strings.<code>.resx` in the same change. Correcting only a typo is not one.
- Translate the meaning, as short as the English. German uses "du", French "vous", Spanish "tú", Russian "вы".
- A test may quote a text. Search `tests/` for the old wording.
