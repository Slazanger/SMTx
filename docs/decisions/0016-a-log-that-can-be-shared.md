# 0016: A log on the player's computer, clean enough to be posted

Status: Accepted
Date: 2026-12-26

## Context

Players with a problem cannot see what the app did, and the maintainer cannot help from a description alone. The code already wrote warnings with
`System.Diagnostics.Trace`, but nothing kept them, and a crash left no trace at all. Problems are reported in a public repository, so whatever is in a log
is soon public too. The app handles sign-ins, names of characters and chat.

## Decision

- Everything goes through `Trace`. `AppLog` in `SMTx.App` listens, keeps the last 1,000 entries for the tab "App log" of the options, and writes each at once to `log/smtx.log` in the
  settings folder. At about 1 MB that becomes `smtx.old.log`, so there are never more than two files.
- It also keeps unhandled exceptions, errors that background tasks lose, and each change in the state of a source. If the app did not end as usual, the next start says so.
- The log is in English in every language of the app. Messages from the operating system stay as they are.
- Nothing is sent. The player copies the log or opens its folder.
- Whoever writes a message leaves out tokens, names of characters and chat. `LogPrivacy` then takes out what slipped through: tokens and long random texts, the home folder,
  the names of the user and the computer in paths, IDs of characters, names of EVE's log files, and the names of the player's own characters.

## Alternatives

- **`Microsoft.Extensions.Logging` or Serilog.** Levels per category and many targets, but a new package, a logger in every constructor, and still our own code for privacy.
- **Sending crashes to a service.** Finds problems that nobody reports, but sends data about players away and needs their consent.
- **Logging every request.** Would help with some problems, but fills the file with what is normal.

## Consequences

- `Trace` is global, unlike everything else here. It only goes one way: no part of the app reads it but `AppLog`.
- Cleaning cannot be perfect, such as for names of other pilots in a message from a server. The tab and the form tell players to read the log first.
- A crash inside a native library, such as the graphics driver, leaves no message, only the note at the next start.
- If the log turns out to say too little, a setting for more detail is the next step.
