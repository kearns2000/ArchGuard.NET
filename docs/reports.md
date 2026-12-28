# Reports

`--html` writes a self-contained report that works offline. It shows the outcome, scan scope, rules, new violations, accepted violations and stale entries, then details grouped by rule and module.

`--mermaid` writes a full dependency view for the selected scope, including permitted edges. Cyclic and forbidden edges are labelled. The diagram is the scanned graph, not a graph of the entire solution. If the diagram is truncated, the report names the omitted nodes.

The original `MermaidDependencyGraphWriter.Write` API still writes the violation-only graph used in 1.0.0.

A small generated example lives in [`docs/examples`](examples).
