# State hashes

`dotnet run -c Release -- hash 3 1 [Name=value ...]` prints a digest of the whole state after 3 days on seed 1.
A change that should not change behaviour must leave the digest of the switches-off configuration as it is.

| Date | Configuration | Digest | Note |
|---|---|---|---|
| 2026-12-16 | before the roadmap; today `AnimalPathfinding=false` | `b4a01a42a65f86e6` | the town as of `cb99d7a` |
| 2026-12-16 | defaults after packet 0.3 (animals find a way, give up chases) | `75a125fe8e79d51c` | |
| 2026-12-16 | defaults after the review fixes of 0.3 (a path is for one goal; adjacent attackers strike) | `354405e9f5645dfe` | stage 1 switches off |
| 2026-12-16 | defaults after stage 1 (attention, confidence, source memory on; sleep off) | `e433d7bf0083fccb` | the three off = `354405e9f5645dfe`; also animals off = `b4a01a42a65f86e6` |
| 2026-12-16 | defaults after stage 2 (drives, working memory, illness on) | `a2080f272e76e9f9` | the three off = `e433d7bf0083fccb` |
| 2026-12-17 | defaults after stage 4 (talk anywhere, trust, lies, relations, requests on) | `fa350b006793cfac` | the five off = `a2080f272e76e9f9` |
| 2026-12-17 | defaults after stage 5 (prices, seasons, board, life cycle on; breeding, warn-only off) | `6d3007622c1a215a` | the four off = `fa350b006793cfac` |
| 2026-12-17 | stage 6.0 hooks (switches off): the same defaults, now also measured over 12 days | `6d3007622c1a215a`; `hash 12 1` = `356e90f98927c153`; `hash 12 1 Policy=Brain` = `24b33ede9183dbe8` | life cycle deaths start after day 3, so behaviour-changing packets from stage 6 on are checked over 12 days too |
| 2026-12-17 | defaults after stages 6-12 (every new switch off) | `6d3007622c1a215a`; `hash 12 1` = `356e90f98927c153`; `hash 12 1 Policy=Brain` = `24b33ede9183dbe8` | unchanged since stage 5; `hash 3 1 Breeding=true WarnOnly=true` = `1345fd5933859278` |
