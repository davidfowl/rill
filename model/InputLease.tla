----------------------------- MODULE InputLease -----------------------------
EXTENDS Naturals, FiniteSets
CONSTANT UnsafeRetain

\* A turn owns a connection exclusively. Either worker can take the next turn.
\* Zero means absent. The pool consists of the unreferenced buffers.
Workers == 1..2
Connections == 1..2
Buffers == 1..4
VARIABLES turn, spare, slot, unread, bytes
vars == <<turn, spare, slot, unread, bytes>>
Held == ({spare[w] : w \in Workers} \cup {slot[c] : c \in Connections}) \ {0}
Active == {turn[w] : w \in Workers} \ {0}
Input(w,c) == IF slot[c] = 0 THEN spare[w] ELSE slot[c]

Init ==
    /\ turn = [w \in Workers |-> 0]
    /\ spare = [w \in Workers |-> 0]
    /\ slot = [c \in Connections |-> 0]
    /\ unread = {}
    /\ bytes = [b \in Buffers |-> 0]

Take(w,c) ==
    /\ turn[w] = 0 /\ c \notin Active
    /\ turn' = [turn EXCEPT ![w] = c]
    /\ UNCHANGED <<spare, slot, unread, bytes>>

\* bytes is a ghost tag identifying the stream in each unread buffer.
Receive(w,c) ==
    /\ turn[w] = c /\ c \notin unread
    /\ \E b \in (IF Input(w,c) = 0 THEN Buffers \ Held ELSE {Input(w,c)}) :
        /\ spare' = IF slot[c] = 0 THEN [spare EXCEPT ![w] = b] ELSE spare
        /\ bytes' = [bytes EXCEPT ![b] = c]
    /\ unread' = unread \cup {c}
    /\ UNCHANGED <<turn, slot>>

Consume(w,c) ==
    /\ turn[w] = c /\ c \in unread
    /\ unread' = unread \ {c}
    /\ bytes' = [bytes EXCEPT ![Input(w,c)] = 0]
    /\ UNCHANGED <<turn, spare, slot>>

Grow(w,c) ==
    /\ turn[w] = c /\ c \in unread
    /\ \E b \in Buffers \ Held :
        /\ slot' = [slot EXCEPT ![c] = b]
        /\ bytes' = [bytes EXCEPT ![b] = bytes[Input(w,c)], ![Input(w,c)] = 0]
    /\ spare' = IF slot[c] = 0 THEN [spare EXCEPT ![w] = 0] ELSE spare
    /\ UNCHANGED <<turn, unread>>

\* FinishInput precedes publication. A drained slot can refill an empty
\* worker cache. Dropping the connection releases its slot unconditionally.
Finish(w,c,drop) ==
    LET keep == ~drop /\ c \in unread
        transfer == keep /\ slot[c] = 0
        cache == ~drop /\ ~keep /\ spare[w] = 0
    IN
    /\ turn[w] = c
    /\ turn' = [turn EXCEPT ![w] = 0]
    /\ slot' = [slot EXCEPT ![c] = IF keep THEN Input(w,c) ELSE 0]
    /\ spare' = [spare EXCEPT ![w] =
                   IF transfer /\ ~UnsafeRetain THEN 0 ELSE IF cache THEN slot[c] ELSE @]
    /\ unread' = IF drop THEN unread \ {c} ELSE unread
    /\ bytes' = IF drop /\ c \in unread THEN [bytes EXCEPT ![Input(w,c)] = 0] ELSE bytes

Next ==
    \E w \in Workers, c \in Connections :
        \/ Take(w,c)
        \/ Receive(w,c)
        \/ Consume(w,c)
        \/ Grow(w,c)
        \/ Finish(w,c,FALSE)
        \/ Finish(w,c,TRUE)

InputSafety ==
    /\ Cardinality(Active) = Cardinality({w \in Workers : turn[w] # 0})
    /\ Cardinality(Held) = Cardinality({w \in Workers : spare[w] # 0}) +
                            Cardinality({c \in Connections : slot[c] # 0})
    /\ \A c \in unread :
        IF slot[c] # 0 THEN bytes[slot[c]] = c
        ELSE \E w \in Workers : turn[w] = c /\ spare[w] \in {b \in Buffers : bytes[b] = c}

Spec == Init /\ [][Next]_vars
=============================================================================
