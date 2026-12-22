# Synthetic release rehearsal

Pause cutover if replication lag exceeds 30 seconds.

Record the replica position before switching the read endpoint. If the queue is still draining, keep traffic on the original cluster.

A failed rehearsal requires a new readiness check. See [[recovery]] for the separate failback procedure.
