---
paths:
  - "**/*.resx"
  - "**/*.axaml"
  - "**/*.md"
  - "src/SMTx.App/**/*.cs"
  - "src/SMTx.Map/**/*.cs"
---

# Terminology: what things in EVE are called

Players read this app beside the game, so it uses the same words as the game and its players. This applies to all text: the app, docs, release notes, commit messages.
How to write is in `language.md`. Words that could mean two things, and the app's own concepts, are in `glossary.md`.

1. **A thing in the game has CCP's name**: items, ships, structures, skills, sites, places, mechanics. Look it up in `types.jsonl` or `groups.jsonl` of
   the export (`artifacts/sde/<release>/`), never from memory. CCP renames things.
2. **Where all players use an unofficial word, prefer it** in labels and hints. The "Write" column has the final say.
3. **Never describe a term instead of using it.** Do not write "how well a system is defended" when you mean "ADM". If newcomers need help, put the
   explanation after the term, in a hint.
4. **Do not invent a term.** If neither the export, CCP's pages nor the [EVE University wiki](https://wiki.eveuniversity.org/) has a name for it, ask the user. When
   a new term is settled, add it here.
5. Do not use slang, jokes or insults just to sound like a player.

## Official and unofficial names

| Official | Unofficial | Write | Not |
|---|---|---|---|
| High, low and null security | highsec, lowsec, nullsec | Highsec, Lowsec, Nullsec | HighSec, high-sec |
| Security status, unrounded | TrueSec | TrueSec | exact security |
| Stargate | gate | gate; stargate where unclear | portal |
| | regional gate | regional gate | exit |
| | gatecamp, camp | gatecamp; camp where the gate is clear | gate camp, blockade |
| Ansiblex Jump Bridge | Ansiblex, jump bridge, JB | jump bridge; Ansiblex for the structure | jump gate |
| Cynosural field | cyno | cyno | |
| Pharolux Cyno Beacon | cyno beacon | cyno beacon | jump beacon |
| Jump Drive Calibration | JDC | in full, JDC where space is short | |
| Jump Fuel Conservation, Jump Freighters | JFC, JF | in full, JFC and JF where space is short | |
| Helium, Hydrogen, Nitrogen and Oxygen Isotopes | isotopes, topes | isotopes | jump fuel |
| Jump fatigue | fatigue | jump fatigue | tiredness |
| | midpoint, mid | midpoint | stop |
| | polarised | polarised | emanation lock, locked |
| Sovereignty | sov | sovereignty as a title, sov inside a phrase | |
| Sovereignty Hub | sov hub | Sovereignty Hub | IHub, infrastructure hub |
| | sov campaign | sov campaign | fight over sovereignty |
| Command Node | node | command node | |
| Activity Defense Multiplier | ADM | ADM | defence level |
| Vulnerability window | timer | vulnerable, vulnerability window | open to attack |
| Capital system | | capital system | home system |
| Capsule | pod | pod; Capsule as the name of the type | escape pod |
| Directional scanner | d-scan | d-scan as a title, directional scanner in instructions | radar |
| Local | local | Local | local chat |
| Fleet boss | | fleet boss: holds the fleet in the game | leader |
| | FC | FC: commands the fleet | leader |
| | solo | solo | alone |
| | hostile, neut, blue | hostile, neutral, blue | enemy, except in faction warfare |
| | no visual, NV | no visual | not seen |
| NPC kills | ratting | NPC kills for the number, ratting for the activity | mobs |
| Cosmic signature, cosmic anomaly | sig, anom | signature, anomaly | site |
| Home station, jump clone | | home station, jump clone | spare body |
| Metaliminal Electrical, Exotic Matter, Gamma Ray Storm, Plasma Firestorm | | Metaliminal storm; Electrical, Exotic, Gamma, Plasma | weather |
| EM, thermal, kinetic, explosive | | the same | electromagnetic |
| EVE time | UTC | EVE time. "EVE time (UTC)" once, where it is explained | server time |
| New Eden | | New Eden | the galaxy |

## Other languages

- Use the export's name in that language. Where the export only has the English name, the client shows English too: keep it, do not translate it.
- For unofficial words, use what players write in that language. If unsure, keep the English one.

## Not covered

Names in code, resource keys, and words that the intel parser reads. The parser accepts every spelling that players use.
