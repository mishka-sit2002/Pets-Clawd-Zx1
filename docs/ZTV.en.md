# ZTV: Zx1 Version Technology

Russian version: [ZTV.ru.md](ZTV.ru.md)

This is how we count versions at Zx1. Format: `X.Y.Z` or `X.Y.Z-beta`.

## Rules

1. **Main versions** are `X.Y.0`: `0.1.0`, `0.2.0`, `0.3.0`… A main version holds one "generation".
2. **`X.Y.5` is a beta of the next main version.** `0.1.5` is a beta for `0.2.0`, `0.2.5` is a beta for `0.3.0`.
3. **A main version is a beta first too.** It stays a beta until a specific date, and only then is released as a full version.

## The path of a main version

| Stage | What it is | GitHub tag |
|---|---|---|
| `X.Y.5` of the previous generation | closed beta among Zx1 | not published |
| `X.Y.0` closed beta | a closed beta again | not published |
| `X.Y.0` Open Labs | open beta | `vX.Y.0-beta` (pre-release) |
| `X.Y.0` final | full version, the final update of the generation | `vX.Y.0` |

> **Exception:** the patch for `0.2.0` was due on November 30 and came out only on December 2. Because of the delay, `0.2.5` ships once as Open Labs (an open beta, tag `v0.2.5-beta`, pre-release). This does not change the rule above.

## History

| Version | What it is |
|---|---|
| `0.1.0` | the first version, one generation |
| `0.1.5` | closed beta among Zx1 (a beta for 0.2.0) |
| `0.2.0` | closed beta |
| `0.2.0` Open Labs | open beta, released on GitHub (`v0.2.0-beta`) |
| `0.2.0` | **full version**, the final update of the generation (New Year) |
| `0.2.5` | Open Labs (a one-time exception), a beta for `0.3.0`, December 6 (`v0.2.5-beta`) |

## Order and updates

`0.2.0-beta` < `0.2.0` < `0.2.5` < `0.3.0`.

The Clawd updater works the same way: it offers beta versions (`-beta` and `X.Y.5`) only to those who are on a beta themselves or turned on "Get beta versions" in settings. Everyone gets a full version.

## License

ZTV is distributed under the **MIT** license, like the whole repository.

A note for Google employees who flew in by accident and wanted to "borrow" the version counting system: take it, we will be glad. Put Zx1 in the acknowledgements and everyone is happy. (We considered GPL purely for laughs: then you would have to open your own versioning system too.)
