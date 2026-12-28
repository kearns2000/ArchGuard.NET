# Dependency graph

This diagram shows the scanned scope only. It is not a graph of the entire solution.

```mermaid
flowchart LR
    Claims_1c85c122["Claims"]
    Submissions_541db6ca["Submissions"]
    Claims_1c85c122 -->|forbidden| Submissions_541db6ca
```

Legend:
- permitted: allowed dependency in the selected scope
- forbidden: dependency that failed a configured rule
- cyclic: directed edge that participates in a cycle
