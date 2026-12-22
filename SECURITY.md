# Security

This agent is designed to be safe to run on a production server and
safe to publish as open source. Assume an attacker has read every line
of this code — security comes from the design, not from obscurity.
No software is gap-free; the goal is the smallest possible attack
surface, defense in depth, and honest documentation of the boundaries.

## Attack surface, by design

- **No network listener.** The agent opens no port and accepts no
  connections. There is nothing to connect to.
- **No command execution.** It never runs commands, scripts, or
  plugins, and has no mechanism to be told to. Event message text is
  data only: never executed, never used as a path, never used as a
  command.
- **No credentials.** It stores none and asks for none.
- **No outbound traffic.** Data stays in local JSON files until a
  future, separately reviewed shipping stage exists.
- **One dependency.** Microsoft's own `System.Diagnostics.EventLog`
  package, version-pinned. Every dependency is auditable surface;
  the list stays short on purpose.

## Untrusted input handling

Event log messages are treated as untrusted. Anyone who can write to
an event log controls that text, so the parser:

- Caps message length at 4,096 characters
- Strips control characters, including newlines, so one event cannot
  forge extra records in the JSON file (log injection) or smuggle
  terminal escape sequences
- Searches for the KB number with a 100 ms regex timeout (ReDoS guard)
  and only accepts the strict `KB` + 6–8 digits shape
- Builds JSON with the real serializer, never string concatenation
  (JSON injection guard)
- Builds output file names from the date only (path traversal guard)

## Resource protection

- Rate limit: at most 100 events/minute are written; excess is
  dropped with a warning, never silently
- Daily files rotate at 10 MB so an event flood cannot fill the disk
- One malformed event cannot crash the agent; failures are logged
  and watching continues
- Narrow Event Log subscription (two Event IDs, one provider):
  Windows filters before our code sees anything

## Privilege

- Runs as a console program in v0.1. The future Windows Service
  version will use a least-privilege account (virtual service account
  or gMSA), with write access only to its output folder.
- Reading the System log does not require administrator rights.
  The future Security-log (login) collector is opt-in because that
  log is restricted and login data is sensitive.

## Data handling

- Output contains server name, patch KB numbers, results, and event
  messages. Treat the output folder as operational data: restrict
  its ACL to administrators and the service account.
- Demo/sample data in this repo is invented. No real hostnames,
  serial numbers, or employer data are ever committed.

## Future stages, security gates

Each roadmap stage re-opens the threat model before it ships:

- **Service wrapper:** least-privilege account, output-folder ACLs,
  signed binaries before any production recommendation
- **Login monitoring:** opt-in, filtered logon types, sensitive-data
  handling and retention limits
- **Central listener:** authenticated, encrypted transport (TLS with
  client authentication), strict message size/schema validation,
  rate limiting — designed as an internet-hostile boundary even on
  a LAN
- **Dashboard:** authenticated access, read-only views, no agent
  control path from the web tier
- **Updates:** no auto-update without signature verification

## Reporting

Found a hole? Open an issue describing the class of problem. Please
do not include real server data in reports.
