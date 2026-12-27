----------------------------- MODULE TxLease -----------------------------
EXTENDS Naturals, FiniteSets

\* One connection slot, two incarnations, two blocks. Each generated reply
\* can be accepted in two parts. The kernel may release any nonempty subset
\* of its holds for one stream, including after abort and slot reuse.
CONSTANT UnsafeReuse
Blocks == 1..2
Streams == 1..2
VARIABLES stream, pending, left, version, tickets, seq, free
vars == <<stream, pending, left, version, tickets, seq, free>>
Held(b) == {t \in tickets : t.block = b}
Init ==
    /\ stream = 1 /\ pending = 0 /\ left = 0
    /\ version = [b \in Blocks |-> 0]
    /\ tickets = {} /\ seq = 3 /\ free = Blocks

Fill(b) ==
    /\ stream \in Streams /\ pending = 0 /\ b \in free /\ version[b] < 2
    /\ version' = [version EXCEPT ![b] = @ + 1]
    /\ pending' = b /\ left' = 2 /\ free' = free \ {b}
    /\ UNCHANGED <<stream, tickets, seq>>

\* seq wraps at four. Never reuse a live identity on the same stream.
Accept(n, copy) ==
    /\ pending # 0 /\ n \in 1..left
    /\ copy \/ \A t \in tickets : t.stream # stream \/ t.id # seq
    /\ tickets' = IF copy THEN tickets ELSE
         tickets \cup {[block |-> pending, generation |-> version[pending],
                         stream |-> stream, id |-> seq]}
    /\ seq' = IF copy THEN seq ELSE (seq + 1) % 4
    /\ left' = left - n
    /\ pending' = IF n = left THEN 0 ELSE pending
    /\ UNCHANGED <<stream, version, free>>

Close ==
    /\ stream \in Streams
    /\ stream' = stream + 1 /\ pending' = 0 /\ left' = 0 /\ seq' = 3
    /\ UNCHANGED <<tickets, version, free>>

Release ==
    \E s \in Streams, batch \in SUBSET tickets :
        /\ batch # {} /\ \A t \in batch : t.stream = s
        /\ tickets' = tickets \ batch
        /\ UNCHANGED <<stream, pending, left, version, seq, free>>

Recycle(b) ==
    /\ b # pending /\ b \notin free /\ (UnsafeReuse \/ Held(b) = {})
    /\ free' = free \cup {b}
    /\ UNCHANGED <<stream, pending, left, version, tickets, seq>>

Next ==
    \/ \E b \in Blocks : Fill(b) \/ Recycle(b)
    \/ \E n \in 1..2, copy \in BOOLEAN : Accept(n, copy)
    \/ Close \/ Release
    \/ stream = 3 /\ free = Blocks /\ UNCHANGED vars

Spec == Init /\ [][Next]_vars /\ WF_vars(Release)
        /\ \A b \in Blocks : WF_vars(Recycle(b))

LeaseSafety ==
    /\ pending \notin free /\ (pending = 0) = (left = 0)
    /\ \A t \in tickets :
        /\ t.block \notin free
        /\ version[t.block] = t.generation
        /\ Cardinality({u \in tickets : u.stream = t.stream /\ u.id = t.id}) = 1
RetiredReturns == \A b \in Blocks : (pending # b /\ b \notin free) ~> (b \in free)
=============================================================================
