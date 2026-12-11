# Dealer Quote-to-Order POC

> **Demo: fictional company and data.** Northwoods Demo Supply is an invented building-materials dealer platform. Every customer, product, price and document in this repository is synthetic.

A small, runnable proof of concept of one slice of a B2B building-materials dealer platform: **configure → quote → order → ERP**, plus an EDI lane and an AI-agent lane that share the same order pipeline. Runs offline on one laptop with one command.

Status: Milestone 0 (skeleton) in progress. The quick start, architecture diagram and the real / simulated / concept table are filled in as milestones land.

## Real, simulated, concept

| Class | Meaning | In this repo |
|---|---|---|
| Real | Code in this repository does the work | Filled in per milestone |
| Simulated | Stand-in for a system this project does not own | ERP (`src/MockErp`), trading partner, hosted model |
| Concept | Static mock-up of an idea that is not built | None yet |

## AI-assistance note

This repository was built spec-first with Claude Code from a build specification that is kept outside the repository. Hand-written parts carry a `// HAND-WRITTEN: Brandon Clark` header and are committed by the author himself; AI-assisted commits carry the tool's co-author trailer.

## License

MIT. See [LICENSE](LICENSE).
