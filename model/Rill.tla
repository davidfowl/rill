----------------------------- MODULE Rill -----------------------------
EXTENDS Naturals, Sequences, FiniteSets, TLC

(** One home worker and one optional thief. Two slots exercise the
    steal threshold. Slot 1 carries the distinguished connection timer.
    The other slot competes for the same ready FIFO. *)
CONSTANTS MaxGeneration, Steal
Slots == {1, 2}
Workers == {1, 2}
Idle == 0
Live == {"parked", "waiting", "queued", "owned", "repeat"}
Busy == {"owned", "repeat"}

VARIABLES phase, queue, running, gen, armed, timer, wake, hint
vars == <<phase, queue, running, gen, armed, timer, wake, hint>>

Init ==
    /\ phase = [s \in Slots |-> "closed"]
    /\ queue = <<>>
    /\ running = [w \in Workers |-> Idle]
    /\ gen = [s \in Slots |-> 0]
    /\ armed = {}
    /\ timer = "none"
    /\ wake = 0
    /\ hint = FALSE

Enqueue(s) == IF phase[s] = "queued" THEN queue ELSE Append(queue,s)
Owner(s) == {w \in Workers : running[w] = s}

Admit(s) ==
    /\ phase[s] = "closed" /\ gen[s] < MaxGeneration
    /\ gen' = [gen EXCEPT ![s] = @ + 1]
    /\ phase' = [phase EXCEPT ![s] = "queued"]
    /\ queue' = Enqueue(s)
    /\ UNCHANGED <<running,armed,timer,wake,hint>>

Take(w) ==
    /\ running[w] = Idle /\ Len(queue) > 0
    /\ IF w = 1 THEN wake = 0 ELSE Steal /\ Len(queue) >= 2
    /\ running' = [running EXCEPT ![w] = Head(queue)]
    /\ queue' = Tail(queue)
    /\ phase' = [phase EXCEPT ![Head(queue)] = "owned"]
    /\ UNCHANGED <<gen,armed,timer,wake,hint>>

(** The home poller receives a readiness tag. Model delayed events from
    any older lifetime. Only current, armed notifications can add work.
    A level registration may report a duplicate before the next turn. *)
Ready(s,tag) ==
    /\ running[1] = Idle /\ wake = 0
    /\ tag > 0 /\ tag <= gen[s]
    /\ IF tag = gen[s] /\ s \in armed
          THEN /\ phase' = [phase EXCEPT ![s] = "queued"]
               /\ queue' = Enqueue(s)
               /\ armed' = IF Steal THEN armed \ {s} ELSE armed
          ELSE UNCHANGED <<phase,queue,armed>>
    /\ UNCHANGED <<gen,running,timer,wake,hint>>

(** Schedule, replace and cancel are serialized by the heap lock. *)
ChangeTimer(value) ==
    /\ phase[1] \in Busy /\ ~hint
    /\ value \in {"future", "none"}
    /\ timer' = value
    /\ UNCHANGED <<phase,queue,running,gen,armed,wake,hint>>

(** TakeDue drops the heap lock before the home queue lock is taken.
    A thief can finish, cancel, replace or close in the gap. *)
Expire ==
    /\ running[1] = Idle /\ wake = 0 /\ timer = "future"
    /\ timer' = "due" /\ wake' = gen[1]
    /\ UNCHANGED <<phase,queue,running,gen,armed,hint>>

Notify ==
    /\ wake # 0 /\ wake' = 0
    /\ IF wake # gen[1] \/ phase[1] = "closed"
          THEN UNCHANGED <<phase,queue,armed,hint>>
          ELSE IF phase[1] \in Busy
               THEN /\ phase' = [phase EXCEPT ![1] = "repeat"]
                    /\ UNCHANGED <<queue,armed,hint>>
               ELSE /\ hint' = TRUE
                    /\ armed' = IF Steal THEN armed \ {1} ELSE armed
                    /\ phase' = [phase EXCEPT ![1] = "queued"]
                    /\ queue' = Enqueue(1)
    /\ UNCHANGED <<running,gen,timer>>

(** A hint is only a reason to look at the heap. Only a still-due entry
    is claimed. This action includes the callback's linearization point. *)
CheckTimer ==
    /\ phase[1] \in Busy /\ hint
    /\ timer' = IF timer = "due" THEN "none" ELSE timer
    /\ hint' = FALSE
    /\ UNCHANGED <<phase,queue,running,gen,armed,wake>>

(** Publishing work relinquishes ownership under the home lock. A due
    notification during a stolen callback overrides the requested wait. *)
Publish(w,result) ==
    LET s == running[w] IN
    /\ s # Idle /\ (s # 1 \/ ~hint)
    /\ result \in {"waiting","parked","queued","closed"}
    /\ LET next == IF phase[s] = "repeat" /\ result # "closed"
                      THEN "queued" ELSE result IN
       /\ phase' = [phase EXCEPT ![s] = next]
       /\ running' = [running EXCEPT ![w] = Idle]
       /\ queue' = IF next = "queued" THEN Enqueue(s) ELSE queue
       /\ armed' = CASE next = "waiting" -> armed \cup {s}
                       [] next = "queued" /\ ~Steal -> armed
                       [] OTHER -> armed \ {s}
       /\ hint' = IF s = 1 THEN phase[s] = "repeat" /\ next # "closed" ELSE hint
       /\ timer' = IF s = 1 /\ next = "closed" THEN "none" ELSE timer
    /\ UNCHANGED <<gen,wake>>

(** For a private queue with unchanged read interest, a worker can leave
    the registration untouched. A hint remaining at the callback budget
    still requires service. The model abstracts the watch direction. *)
KeepRead(w) ==
    LET s == running[w] IN
    /\ ~Steal /\ s # Idle /\ s \in armed
    /\ (s # 1 \/ ~hint)
    /\ phase' = [phase EXCEPT ![s] = "waiting"]
    /\ running' = [running EXCEPT ![w] = Idle]
    /\ UNCHANGED <<queue,gen,armed,timer,wake,hint>>

ReadRefinement == [][\A w \in Workers : KeepRead(w) => Publish(w,"waiting")]_vars

Finish(w) == \E r \in {"waiting","parked","queued","closed"} : Publish(w,r)
Next ==
    \/ \E s \in Slots : Admit(s) \/ (\E g \in 1..MaxGeneration : Ready(s,g))
    \/ \E w \in Workers : Take(w) \/ Finish(w) \/ KeepRead(w)
    \/ \E t \in {"future","none"} : ChangeTimer(t)
    \/ Expire \/ Notify \/ CheckTimer
    \/ UNCHANGED vars

(** Assume callbacks return, and an idle home loop eventually checks its
    FIFO even when there are repeated poll notifications. *)
Spec == Init /\ [][Next]_vars /\ WF_vars(Notify) /\ WF_vars(CheckTimer)
        /\ SF_vars(Take(1)) /\ (\A w \in Workers : WF_vars(Finish(w)))

TypeOK ==
    /\ phase \in [Slots -> Live \cup {"closed"}]
    /\ gen \in [Slots -> 0..MaxGeneration]
    /\ running \in [Workers -> Slots \cup {Idle}]
    /\ queue \in Seq(Slots) /\ armed \subseteq Slots
    /\ timer \in {"none","future","due"} /\ hint \in BOOLEAN
    /\ wake \in 0..MaxGeneration

Exclusive ==
    \A s \in Slots :
        /\ Cardinality(Owner(s)) = (IF phase[s] \in Busy THEN 1 ELSE 0)
        /\ Cardinality({i \in DOMAIN queue : queue[i] = s}) =
             (IF phase[s] = "queued" THEN 1 ELSE 0)
        /\ (s \in armed => phase[s] \in Live \ {"parked"})
        /\ (Steal => ((s \in armed) = (phase[s] = "waiting")))
        /\ (phase[s] = "waiting" => s \in armed)

TimerSafety ==
    /\ (phase[1] = "closed" => timer = "none" /\ ~hint)
    /\ (hint => phase[1] \in Busy \cup {"queued"})
    /\ (timer = "due" => wake = gen[1] \/ hint \/ phase[1] = "repeat")
    /\ (phase[1] = "repeat" => running[2] = 1)

QueueProgress == \A s \in Slots : (phase[s] = "queued") ~> (phase[s] \in Busy)
TimerProgress == (timer = "due") ~> (timer # "due")
=======================================================================
