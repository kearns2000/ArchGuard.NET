# Cycle semantics

SF007 builds a directed graph from scanned dependencies, coalesces duplicate edges and ignores edges inside one group.

Namespace groups use the next complete segment under the configured root. `Example.Modules.Claims` does not match `Example.Modules.ClaimsHistory`.

Allowed contract fragments such as `.Contracts` and `.Client` are omitted from the cycle graph when configured.

Strongly connected components are found with Tarjan's algorithm. The reported path is a real closed walk, not a sorted list of component members.

Each cyclic directed edge has a baseline identity of rule, scope, source group and target group. A new edge inside an already accepted component fails. A different example type or display path does not invalidate an accepted edge.
