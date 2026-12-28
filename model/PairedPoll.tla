----------------------------- MODULE PairedPoll ----------------------------
EXTENDS Naturals, FiniteSets
CONSTANTS LosePulse, LoseLatch, LoseBatch
Workers == {1, 2}
VARIABLES phase, posted, consumed, latch, bell, ready, batch, inbox, seen
vars == <<phase, posted, consumed, latch, bell, ready, batch, inbox, seen>>

\* One external wake and one edge per home worker. No rescue from a
\* timeout, new admission, repeated level notification or spurious pulse.
Init ==
    /\ phase = [w \in Workers |-> "run"]
    /\ posted = {} /\ consumed = {} /\ latch = {} /\ bell = FALSE
    /\ ready = {} /\ batch = {} /\ inbox = {} /\ seen = {}

Driver == {w \in Workers : phase[w] \in {"poll", "return"}}
Idle(w) == phase[w] = "park"

\* A producer scheduling an earlier timer. The wake decision is serialized
\* with election and the monitor's release-and-park operation.
Wake(w) ==
    /\ w \notin posted
    /\ posted' = posted \cup {w}
    /\ bell' = (bell \/ w \in Driver)
    /\ latch' = IF w \in Driver \/ Idle(w) \/ LoseLatch THEN latch ELSE latch \cup {w}
    /\ phase' = IF Idle(w) /\ ~LosePulse
                THEN [phase EXCEPT ![w] = "run"] ELSE phase
    /\ UNCHANGED <<consumed, ready, batch, inbox, seen>>

Inspect(w) ==
    /\ phase[w] = "run"
    /\ consumed' = consumed \cup (posted \cap {w})
    /\ phase' = [phase EXCEPT ![w] = "checked"]
    /\ UNCHANGED <<posted, latch, bell, ready, batch, inbox, seen>>

\* Entering Wait after checking timers. A notification in that gap must be
\* remembered even when there was no monitor waiter to pulse.
Elect(w) ==
    /\ phase[w] = "checked"
    /\ phase' = [phase EXCEPT ![w] =
         IF w \in latch \cup inbox THEN "run"
         ELSE IF Driver = {} THEN "poll" ELSE "park"]
    /\ latch' = latch \ {w}
    /\ seen' = seen \cup (inbox \cap {w})
    /\ inbox' = inbox \ {w}
    /\ UNCHANGED <<posted, consumed, bell, ready, batch>>

Edge(w) ==
    /\ w \notin ready \cup batch \cup inbox \cup seen
    /\ ready' = ready \cup {w}
    /\ UNCHANGED <<phase, posted, consumed, latch, bell, batch, inbox, seen>>

\* The syscall returns outside the gate. A concurrent timer wake may leave
\* an extra eventfd notification before publication.
Collect(w) ==
    /\ phase[w] = "poll"
    /\ bell \/ ready # {}
    /\ phase' = [phase EXCEPT ![w] = "return"]
    /\ batch' = ready /\ ready' = {} /\ bell' = FALSE
    /\ UNCHANGED <<posted, consumed, latch, inbox, seen>>

Deliver(w) ==
    /\ phase[w] = "return"
    /\ phase' = [i \in Workers |->
          IF i = w \/ (Idle(i) /\ ~LoseBatch) THEN "run" ELSE phase[i]]
    /\ seen' = seen \cup (batch \cap {w})
    /\ inbox' = inbox \cup (batch \ {w})
    /\ batch' = {}
    /\ UNCHANGED <<posted, consumed, latch, bell, ready>>

Step(w) == Inspect(w) \/ Elect(w) \/ Collect(w) \/ Deliver(w)
Next == \E w \in Workers : Step(w) \/ Edge(w) \/ Wake(w)
Spec == Init /\ [][Next]_vars /\ (\A w \in Workers : WF_vars(Step(w)))

Exclusive == Cardinality(Driver) <= 1
NoStrandedPeer == \A w \in Workers :
    Idle(w) => (Driver # {} /\ w \notin (posted \ consumed) \cup inbox)
NoLostWake == \A w \in Workers :
    (phase[w] = "poll" /\ w \in posted \ consumed) => bell
EventuallyServiced == \A w \in Workers :
    /\ (w \in posted ~> w \in consumed)
    /\ (w \in ready ~> w \in seen)
=============================================================================
