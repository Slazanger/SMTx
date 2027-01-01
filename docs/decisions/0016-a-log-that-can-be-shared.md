# 0016: A log on the player's computer that is safe to post

Status: Accepted
Date: 2026-12-26

## Context

Players with a problem cannot see what the app did, and the maintainer cannot help from a description alone. The code already wrote warnings with
`System.Diagnostics.Trace`, but nothing kept them, and a crash left no trace at all. Problems are reported in a public repository, so whatever is in a log
soon becomes public too. The app handles sign-ins, names of characters and chat.

## Decision

- Everything goes through `Trace`. `AppLog` in `SMTx.App` listens, keeps the last 1,000 entries for the "App log" tab in the options, and immediately writes each one to `log/smtx.log` in
  the settings folder. At about 1 MB that file becomes `smtx.old.log`, so there are never more than two files.
- It also records unhandled exceptions, errors that would be lost in background tasks, and every change in the state of a data source. If the app did not close normally, the log says so at the next start.
- The log is in English, whatever language the app is in. Messages from the operating system are left as they are.
- Nothing is sent. The player copies the log or opens its folder.
- Code that writes a message must leave out tokens, character names and chat. `LogPrivacy` then removes anything that slipped through: tokens and long random texts, the home folder,
  the names of the user and the computer in paths, IDs of characters, names of EVE's log files, and the names of the player's own characters.

## Alternatives

- **`Microsoft.Extensions.Logging` or Serilog.** Levels per category and many targets, but a new package, a logger in every constructor, and we would still need our own code for privacy.
- **Sending crashes to a service.** Finds problems that nobody reports, but sends data about players to a third party and needs their consent.
- **Logging every request.** Would help with some problems, but fills the file with routine entries.

## Consequences

- `Trace` is global, unlike everything else here. It only goes one way: `AppLog` is the only part of the app that reads it.
- Cleaning cannot be perfect: a message from a server may contain the names of other pilots, for example. The tab and the form tell players to read the log first.
- A crash inside a native library, such as the graphics driver, leaves no message apart from the note at the next start.
- If the log turns out to say too little, a setting for more detail is the next step.
