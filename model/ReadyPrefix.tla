---------------------------- MODULE ReadyPrefix ----------------------------
EXTENDS Naturals, Sequences, FiniteSets
CONSTANTS TailFirst, LoseTerminal
VARIABLES prefix, linked, queued, count, fifo, marked, expected
vars == <<prefix, linked, queued, count, fifo, marked, expected>>

Slots == 1..3
\* Zero stands for a cookie rejected by the generation check.
Batches == UNION { [1..n -> 0..3] : n \in 1..3 }
Members(q) == { q[i] : i \in DOMAIN q }

Init ==
    /\ prefix = <<>> /\ linked = <<>> /\ queued = {}
    /\ count = 0 /\ fifo = <<>>
    /\ marked = {} /\ expected = {}

\* The original queue merges each notification in order.
Offer(q, id) ==
    IF id = 0 \/ id \in Members(q) THEN q ELSE Append(q, id)
RECURSIVE Merge(_, _)
Merge(q, batch) ==
    IF batch = <<>> THEN q ELSE Merge(Offer(q, Head(batch)), Tail(batch))

\* Select only the first occurrence of each live, unqueued slot.
Compact(batch) ==
    LET positions == [i \in DOMAIN batch |-> i]
        keep == SelectSeq(positions, LAMBDA i :
                    /\ batch[i] \in Slots \ queued
                    /\ \A j \in 1..(i-1) : batch[j] # batch[i])
    IN [k \in DOMAIN keep |-> batch[keep[k]]]

\* One terminal notification at position k, or none when k = 0.
\* Check the obligation to drain on the next turn of that stream.
Poll(batch, k) ==
    /\ prefix = <<>>  \* Reusing the poll buffer must not drop a ready slot.
    /\ LET fresh == Compact(batch) IN
        /\ prefix' = IF count = 0 THEN fresh ELSE <<>>
        /\ linked' = IF count = 0 THEN linked ELSE linked \o fresh
        /\ queued' = queued \cup Members(fresh)
        /\ count' = count + Len(fresh)
    /\ fifo' = Merge(fifo, batch)
    /\ expected' = expected \cup ({ batch[i] : i \in (DOMAIN batch \cap {k}) } \ {0})
    /\ LET id == IF k = 0 THEN 0 ELSE batch[k]
           duplicate == id \in queued \/ (\E j \in 1..(k-1) : batch[j] = id)
       IN marked' = IF id = 0 \/ (LoseTerminal /\ duplicate) THEN marked ELSE marked \cup {id}

\* An admission, yielded turn, or timer notification between dequeues.
Post(id) ==
    /\ linked' = IF id \in queued THEN linked ELSE Append(linked, id)
    /\ count' = IF id \in queued THEN count ELSE count + 1
    /\ queued' = queued \cup {id}
    /\ UNCHANGED <<prefix, marked, expected>>
    /\ fifo' = Offer(fifo, id)

Take ==
    /\ count > 0
    /\ LET useLinked == prefix = <<>> \/ (TailFirst /\ linked # <<>>)
           served == Head(IF useLinked THEN linked ELSE prefix)
       IN
        /\ prefix' = IF useLinked THEN prefix ELSE Tail(prefix)
        /\ linked' = IF useLinked THEN Tail(linked) ELSE linked
        /\ queued' = queued \ {served}
        /\ marked' = marked \ {served}
    /\ count' = count - 1
    /\ expected' = expected \ {Head(fifo)}
    /\ fifo' = Tail(fifo)

Next == Take \/ (\E id \in Slots : Post(id)) \/ (\E batch \in Batches : \E k \in 0..Len(batch) : Poll(batch,k))
Spec == Init /\ [][Next]_vars /\ WF_vars(Take)
Equivalent ==
    /\ prefix \o linked = fifo
    /\ Members(fifo) = queued
    /\ queued \subseteq Slots
    /\ marked = expected /\ expected \subseteq queued
    /\ count = Len(fifo) /\ count = Cardinality(queued)
Served == \A id \in Slots : (id \in queued) ~> (id \notin queued)
=============================================================================
