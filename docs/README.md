# MurmurKey Documentation

The root [README](../README.md) is the concise setup and current-use guide. The documents here distinguish current implementation from product intent and future capability outlines; a feature in a planning document is not a release commitment.

## Document map

| Document | Purpose |
| --- | --- |
| [product.md](product.md) | Product direction, audiences, principles, and success measures |
| [requirements.md](requirements.md) | Functional and non-functional capability inventory with implementation status |
| [experience.md](experience.md) | Target user journeys, states, current behavior, and accessibility expectations |
| [architecture.md](architecture.md) | Current system, intended boundaries, data flows, and technical decisions |
| [privacy-security.md](privacy-security.md) | Current data handling and security considerations |
| [competitive-landscape.md](competitive-landscape.md) | Competitor capabilities and product implications |
| [plan.md](plan.md) | Workstreams, dependencies, open decisions, and documentation gaps |
| [audit.md](audit.md) | Historical code-audit snapshot from November 28, 2026; findings are not a current issue list |

## Status vocabulary

- **Implemented**: verified against the current code.
- **Partial**: some behavior exists, but the stated requirement is not fully met.
- **Planned**: a capability worth designing and building; no release assignment.
- **Decision required**: product direction is needed before an accurate contract can be written.
- **Not a product goal**: explicitly excluded by an owner decision rather than deferred.

## Source-of-truth rules

- Code and automated tests define implemented behavior.
- Requirements, product, and experience documents record intent and current gaps.
- When a mismatch is found, update the implementation-status description and the intended requirement separately.
- Release sequencing and support boundaries are explicit decisions. Nothing is assigned to an “MVP” merely because it is ambitious.
