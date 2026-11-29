# MurmurKey Documentation

This directory separates verified current behavior from product intent and
future capability outlines. A feature appearing in these documents is not a
release commitment or a statement that it is implemented.

## Document map

| Document | Purpose |
| --- | --- |
| [product.md](product.md) | Product direction, audiences, principles, and success measures |
| [requirements.md](requirements.md) | Functional and non-functional capability inventory |
| [experience.md](experience.md) | User journeys, states, failure behavior, and accessibility expectations |
| [architecture.md](architecture.md) | Current system, intended boundaries, data flows, and technical decisions |
| [privacy-security.md](privacy-security.md) | Data inventory, threat considerations, privacy choices, and retention |
| [competitive-landscape.md](competitive-landscape.md) | Competitor capabilities and implications for MurmurKey |
| [plan.md](plan.md) | Workstreams, dependencies, open decisions, and documentation gaps |
| [audit.md](audit.md) | Open findings from the latest code audit that need a decision or larger work |

## Status vocabulary

- **Implemented**: verified against the current code.
- **Partial**: some behavior exists, but the stated requirement is not fully met.
- **Planned**: a capability worth designing and building; no release assignment.
- **Decision required**: product direction is needed before an accurate contract
  can be written.
- **Not a product goal**: explicitly excluded by an owner decision rather than
  deferred to a later release.

## Source-of-truth rules

- `README.md` at the repository root remains the setup and current-use guide.
- These documents define product and engineering intent.
- Code and automated tests prove implemented behavior.
- When code and docs disagree, record the discrepancy rather than silently
  changing the intended requirement.
- Release boundaries and sequencing are explicit decisions. Nothing is assigned
  to an “MVP” or deferred merely because it is ambitious.
