---------------------------- MODULE Completion ----------------------------
EXTENDS Naturals
CONSTANTS AckReleases, IgnoreToken

\* One reusable connection slot, two incarnations, up to two submissions per
\* direction across both incarnations. Generation belongs to the cell.
Directions == {"read", "write"}
VARIABLES life, closing, phase, generation, owed, acks
vars == <<life, closing, phase, generation, owed, acks>>
Ticket(d) == <<life, d, generation[d]>>

Init ==
    /\ life = 1 /\ closing = FALSE
    /\ phase = [d \in Directions |-> "idle"]
    /\ generation = [d \in Directions |-> 0]
    /\ owed = {} /\ acks = {}

\* An accepted submission owes exactly one original target packet, including
\* immediate IOCP success. A timer can post a write with a read still pending.
Post(d) ==
    /\ life <= 2 /\ ~closing /\ phase[d] = "idle" /\ generation[d] < 2
    /\ generation' = [generation EXCEPT ![d] = @ + 1]
    /\ phase' = [phase EXCEPT ![d] = "posted"]
    /\ owed' = owed \cup {<<life, d, generation[d] + 1>>}
    /\ UNCHANGED <<life, closing, acks>>

BeginClose ==
    /\ life <= 2 /\ ~closing /\ closing' = TRUE
    /\ UNCHANGED <<life, phase, generation, owed, acks>>

Cancel(d) ==
    /\ closing /\ phase[d] = "posted"
    /\ phase' = [phase EXCEPT ![d] = "canceling"]
    /\ acks' = acks \cup {Ticket(d)}
    /\ UNCHANGED <<life, closing, generation, owed>>

\* A cancel response can arrive before the target, after it, or even after
\* slot reuse. Only the negative control retires storage on this response.
Ack(t) ==
    /\ t \in acks
    /\ acks' = acks \ {t}
    /\ LET d == t[2] IN
       phase' = IF AckReleases /\ phase[d] = "canceling" /\ t = Ticket(d)
                THEN [phase EXCEPT ![d] = "idle"] ELSE phase
    /\ UNCHANGED <<life, closing, generation, owed>>

\* Successful, failed and canceled targets all settle the same obligation.
\* An older token is a stale input that must never mark a new cell ready.
Target(d, n) ==
    /\ phase[d] \in {"posted", "canceling"}
    /\ n = generation[d] \/ IgnoreToken
    /\ phase' = [phase EXCEPT ![d] = "ready"]
    /\ owed' = owed \ {<<life, d, n>>}
    /\ UNCHANGED <<life, closing, generation, acks>>

\* The sole owner consumes the last staged byte, or discards it at close.
Release(d) ==
    /\ phase[d] = "ready"
    /\ phase' = [phase EXCEPT ![d] = "idle"]
    /\ UNCHANGED <<life, closing, generation, owed, acks>>

FinishClose ==
    /\ closing /\ \A d \in Directions : phase[d] = "idle"
    /\ life' = life + 1 /\ closing' = FALSE
    /\ UNCHANGED <<phase, generation, owed, acks>>

Next ==
    \/ BeginClose \/ FinishClose
    \/ \E d \in Directions :
         \/ Post(d) \/ Cancel(d) \/ Release(d)
         \/ \E n \in 1..generation[d] : Target(d, n)
    \/ \E t \in acks : Ack(t)
    \/ life = 3 /\ UNCHANGED vars

Settle(d) == closing /\ (Cancel(d) \/ Target(d, generation[d]) \/ Release(d))
Spec == Init /\ [][Next]_vars /\ WF_vars(FinishClose)
        /\ \A d \in Directions : WF_vars(Settle(d))

Held == {d \in Directions : phase[d] \in {"posted", "canceling"}}
CellSafety ==
    /\ owed = {Ticket(d) : d \in Held}
    /\ \A d \in Directions : phase[d] = "canceling" => closing
    /\ life = 3 => \A d \in Directions : phase[d] = "idle"
CloseDrains == \A s \in 1..2 : (life = s /\ closing) ~> (life > s)
=============================================================================
