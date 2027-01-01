---
paths:
  - "**/*.resx"
  - "**/*.axaml"
  - "**/*.md"
  - "**/*.cs"
---

# Language: how text is written

## English

- **British spelling**: colour, centre, grey, defence, licence (noun), polarised, mobilising. CCP's names keep CCP's spelling.
- **Sentence case** everywhere: "Colour scheme", not "Colour Scheme". Capitals only for names, such as Sovereignty Hub, Dotlan or Local.
- Address the player as "you". The app is "SMTx" or "the app", never "we". "They" for a character or pilot.
- Plain words, active voice, present tense. No exclamation marks, no "please", no "simply".
- Contractions are not used: "cannot", "does not".

## Natural English

Correct grammar is not enough: write what a native speaker would say. This goes for the app, docs, code comments and commit messages.
Read each sentence aloud. If it sounds translated, say what it means in your own words and write that down instead.

- Use the usual phrase, even if it is a little longer or less literal. Plain words do not mean odd ones.
- Name the thing. Avoid "what", "those", "the one" and "it" where the reader has to work out what they stand for.
- Use a noun phrase or a possessive instead of a chain of clauses: "a character's clones", not "the clones that a character has".
- Use the verb that normally goes with the noun: settings *apply*, data is *reported*, a list *is empty*.
- Shorten by cutting ideas, not by dropping the words that hold a sentence together.
- Do not change the meaning to make a sentence smoother. If the meaning is unclear, read the code first.

| Not | Write |
|---|---|
| Ships through the gates in the hour that EVE counted last | Ships through the gates in the last hour reported by EVE |
| What follows, and what is avoided, counts for all characters | The settings below and the avoid list apply to all characters |
| The clones of a character as EVE last told them. Null if it never did. | A character's clones, as last reported by EVE. Null if never reported. |
| The active character, who jumps. Null for nobody. | The active character, who is making the jump. Null if there is none. |

## Labels and buttons

- As short as is still clear: one to three words, no full stop. Leave out what the place already says: "Sort by", not "Sort the list by".
- A button is a verb, with its object where that is not obvious: "Copy", "Clear route", "Add waypoint". No "the" or "a".
- An option that is on or off says what happens when it is on: "Hide routine messages". Never "Do not…".
- A heading or tab is a noun: "Jump bridges".

## Hints, messages and errors

- One sentence if possible. Say what it does or what to do, not how it works inside, and do not repeat the label.
- A single phrase or sentence has no full stop. Two sentences or more each have one.
- An empty list says that it is empty, or that filters hide everything. It never leaves open whether something is broken.
- An error says what failed, then the reason: "Sign-in failed: {0}". Use "unavailable" for a service that does not answer, and "unknown" for a missing fact.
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
