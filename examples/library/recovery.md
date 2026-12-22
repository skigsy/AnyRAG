# Synthetic recovery rehearsal

Before failback, compare the last acknowledged write on both clusters. If the target has accepted writes since the switch, reconcile those writes before redirecting traffic.

The recovery plan does not specify a retention period. The replica readiness rule belongs to [[cutover]].
