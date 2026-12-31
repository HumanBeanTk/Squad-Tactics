// Squad Tactics Advanced AI: changes how the game's own AI soldiers fight. Infantry only, both teams.
//
// Patcher.cs moves this into a copy of the game's Assembly-CSharp.dll, one file, and calls it from
// there. So it has to stay one class, without lambdas or try and catch. It needs no BepInEx, and
// works with or without the Squad Tactics mutator. Soldiers the mutator is moving right now, and the
// ones following you, are left alone where it matters.
//
// The list of things worth changing was inspired by PAIO+ by Panchuet. The code is our own.

using System.Collections;
using Lua;
using Pathfinding;
using UnityEngine;

namespace SquadTacticsAI
{
    public static class Hooks
    {
        public const string Version = "0.3";

        const float LieFrom = 120f;                 // metres; the patcher puts the same in the game
        const float CoverRange = 100f;              // they look for cover from an enemy this close, metres
        const float Personal = 5f;                  // closer than this nobody runs past an enemy
        const float Hide = 1.5f, HideHurt = 0.5f;   // heads down until this much is left of "taking fire"
        const float Hurt = 40f;                     // health below this counts as hurt
        const int WaterTag = 3, WaterCost = 150000; // the patcher checks the tag
        const int DropTag = 12, DropCost = 120000;  // as much as 120 metres of walking; free in the game
        const float Stand = 1.58f, Crouched = 0.98f, Lying = 0.48f;      // how high their eyes are

        public static void Started()
        {
            Debug.Log("[SquadTacticsAI] advanced AI " + Version + " is on");
        }

        // On foot, and not somebody the mutator is moving or who follows you.
        static bool Ours(AiActorController man)
        {
            return man.actor != null && !man.isDefaultMovementOverridden && !man.actor.IsSeated()
                && (man.squad == null || !man.squad.HasPlayerLeader());
        }

        static bool HasBlade(AiActorController man)
        {
            return man.actor.activeWeapon != null && man.actor.activeWeapon.IsMeleeWeapon();
        }

        static bool Sees(AiActorController man, float height)
        {
            return ActorManager.CanSeeRayTest(man.actor, man.target,
                man.actor.Position() + Vector3.up * height, man.target.CenterPosition());
        }

        // The game asks how he wants to stand in every frame, for every soldier on the map. Looking that
        // often costs a lot and tells nothing new, so the answer counts for a moment.
        const float Fresh = 0.2f;
        static readonly float[] askedAt = new float[Most * 3];
        static readonly Actor[] askedFor = new Actor[Most * 3];
        static readonly bool[] answer = new bool[Most * 3];

        static bool SeesNow(AiActorController man, float height)
        {
            int index = Index(man);
            if (index < 0) return Sees(man, height);
            index = index * 3 + (height > 1.2f ? 0 : height > 0.7f ? 1 : 2);
            float passed = Time.time - askedAt[index];
            if (passed > Fresh || passed < 0f || askedFor[index] != man.target)
            {
                askedAt[index] = Time.time;
                askedFor[index] = man.target;
                answer[index] = Sees(man, height);
            }
            return answer[index];
        }

        // ---------- Together with the mutator ----------

        // The mutator marks the men of a flanking group, in a value only pilots use. The game sets
        // that anew whenever someone sits down. It's this, minus the direction of the enemy in degrees.
        const float Mark = -8000f;
        const float KeepGoing = 25f;                // they only stop to shoot at enemies this close
        const float KeepWalking = 50f;              // the same for everyone else the mutator is moving
        const float Unnoticed = 40f;                // and hold their fire beyond this, if nobody shoots
        const float Snap = 6f;                      // the map's own cover this close to their spot is better
        const float Taken = 2f, TakenFor = 6f;      // not one that somebody else has just been given
        static readonly Vector3[] Given = new Vector3[16];
        static readonly float[] GivenAt = new float[16];
        static int next, noted;
        static CoverManager known;

        static bool GoingRound(AiActorController man)
        {
            return man.targetFlightHeight <= Mark && man.targetFlightHeight > Mark - 361f && man.isDefaultMovementOverridden
                && man.actor != null && !man.actor.IsSeated();
        }

        static bool IsBeyond(AiActorController man, float distance)
        {
            return man.target == null
                || (man.target.Position() - man.actor.Position()).sqrMagnitude > distance * distance;
        }

        // The mutator sends him to a spot it worked out itself. Is there real cover next to it, on the
        // side the enemy is? Then there. He doesn't have to see that enemy, and mostly he doesn't.
        public static void BeforeOrder(AiActorController man, ref Vector3 place)
        {
            CoverManager covers = CoverManager.instance;
            if (man == null || !GoingRound(man) || covers == null || covers.coverPoints == null) return;
            if (covers != known)
            {
                known = covers;                 // a new match
                noted = 0;
                Debug.Log("[SquadTacticsAI] the map has " + covers.coverPoints.Length + " cover points");
            }
            float way = (Mark - man.targetFlightHeight) * Mathf.Deg2Rad;
            CoverPoint cover = covers.GetCoverPositionAgainstDirection(place,
                new Vector3(Mathf.Sin(way), 0f, Mathf.Cos(way)));
            if (cover == null) return;
            Vector3 spot = cover.transform.position;
            if (Mathf.Abs(spot.y - place.y) > 2f) return;       // on the bridge, not under it
            if ((spot - place).sqrMagnitude > Snap * Snap || WaterLevel.IsInWater(spot + Vector3.up * 0.8f)) return;
            for (int i = 0; i < Given.Length; i++)
                if (Mathf.Abs(Time.time - GivenAt[i]) < TakenFor && (Given[i] - spot).sqrMagnitude < Taken * Taken)
                    return;
            Given[next] = spot;
            GivenAt[next] = Time.time;
            next = (next + 1) % Given.Length;
            place = spot;
            if (noted++ < 5) Debug.Log("[SquadTacticsAI] a flanker goes behind the map's own cover");
        }

        // Everything else it wants to tell us comes with a harmless question, "can he see this place?",
        // while that same value is this, minus what it's about. It's repeated all the time and wears
        // off by itself, so nobody is left with an order nobody remembers.
        const float Message = -9000f;
        const int Hello = 1, FireAt = 2, LieDown = 3, ShakenBy = 4, FireMode = 5, StopFire = 6,
            NoJumping = 7;
        const int Precise = 1, FullAuto = 2;        // 0 is mixed
        const float Lasts = 1.6f;                   // seconds; the mutator repeats it every half second
        const int Most = 1024;
        static readonly Vector3[] aimAt = new Vector3[Most];
        static readonly float[] aimUntil = new float[Most], lieUntil = new float[Most];
        static readonly float[] shaken = new float[Most], shakenUntil = new float[Most];
        static readonly float[] modeUntil = new float[Most], holdUntil = new float[Most];
        const float LastsLong = 10f;                // the one about jumping comes every few seconds
        static readonly float[] stairsUntil = new float[Most];
        static readonly int[] mode = new int[Most];
        static readonly float[] lookedAt = new float[Most];
        static readonly bool[] inSight = new bool[Most];

        // Returns true for a message, so the mutator knows we're here.
        public static void AfterSeesPlace(AiActorController man, Vector3 place, ref bool result)
        {
            if (man == null || man.targetFlightHeight > Message) return;
            int what = Mathf.RoundToInt(Message - man.targetFlightHeight), index = Index(man);
            if (what < Hello || what > NoJumping || index < 0) return;
            result = true;
            float until = Time.time + Lasts;
            if (what == FireAt)
            {
                aimAt[index] = place;
                aimUntil[index] = until;
            }
            else if (what == StopFire) aimUntil[index] = 0f;     // the one he was shooting at is dead
            else if (what == LieDown) lieUntil[index] = until;
            else if (what == NoJumping) stairsUntil[index] = Time.time + LastsLong;
            else if (what == ShakenBy)
            {
                shaken[index] = Mathf.Clamp01(place.x);
                shakenUntil[index] = until;
            }
            else if (what == FireMode)
            {
                mode[index] = Mathf.RoundToInt(place.x);
                modeUntil[index] = until;
            }
        }

        static int Index(AiActorController man)
        {
            return man.actor != null && man.actor.actorIndex >= 0 && man.actor.actorIndex < Most
                ? man.actor.actorIndex : -1;
        }

        // Whether something we were told still counts. The clock starts again with a new match.
        static bool Now(float[] until, int index)
        {
            return index >= 0 && until[index] > Time.time && until[index] <= Time.time + Lasts;
        }

        static int ModeOf(int index)
        {
            return Now(modeUntil, index) ? mode[index] : 0;
        }

        static float ShakenLevel(AiActorController man)
        {
            int index = Index(man);
            return Now(shakenUntil, index) ? shaken[index] : 0f;
        }

        static float EyesOf(AiActorController man)
        {
            return man.actor.stance == Actor.Stance.Prone ? Lying
                : man.actor.stance == Actor.Stance.Crouch ? Crouched : Stand;
        }

        // ---------- Cover ----------

        // The game only lets them look for cover inside towns. Now also anywhere else when they're shot
        // at, have to reload, or see an enemy who isn't far away.
        public static bool MayTakeCover(AiActorController man, bool inTown)
        {
            if (inTown) return true;
            if (!Ours(man)) return false;
            if (man.IsTakingFire() || man.IsReloading()) return true;
            return man.target != null && man.HasSpottedTarget()
                && (man.target.Position() - man.actor.Position()).sqrMagnitude < CoverRange * CoverRange;
        }

        // Bullets close by: head down for a moment, then back up to answer. Longer when he's hurt.
        public static void AfterHide(AiActorController man, TimedAction takingFire, ref bool result)
        {
            if (!result && ShakenLevel(man) >= 0.8f)
            {
                result = true;
                return;
            }
            if (result || !Ours(man) || !man.IsTakingFire() || man.RecentlyFired(0.2f)) return;
            if (takingFire.Remaining() > (man.actor.health < Hurt ? HideHurt : Hide)) result = true;
        }

        // ---------- Stances ----------

        // Crouching is good, unless all he sees then is the wall in front of him.
        public static void AfterCrouch(AiActorController man, ref bool result)
        {
            if (Now(lieUntil, Index(man)) && !man.IsMoving())
            {
                result = true;                  // in case his weapon can't be used lying down
                return;
            }
            if (!result || !Ours(man) || man.InCover()) return;
            if (HasBlade(man)) result = false;
            else if (man.target != null && man.HasSpottedTarget() && !man.IsMoving() && !man.IsTakingFire()
                && !SeesNow(man, Crouched) && SeesNow(man, Stand)) result = false;
        }

        // Lying down is for long range in the open. Not for cover, and not on the way there.
        public static void AfterProne(AiActorController man, bool hasPath, bool inTown, float distance,
            ref bool result)
        {
            if (Now(lieUntil, Index(man)))      // the mutator: nothing to hide behind here
            {
                result = !hasPath && man.actor.activeWeapon != null && man.actor.activeWeapon.allowProne;
                return;
            }
            if (!Ours(man)) return;
            bool cover = man.InCover() || man.IsMovingToCover();
            if (result)
            {
                if (cover || HasBlade(man)) result = false;
                return;
            }
            Weapon weapon = man.actor.activeWeapon;
            if (cover || hasPath || inTown || distance < LieFrom || weapon == null || !weapon.allowProne
                || weapon.IsMeleeWeapon() || man.target == null || !man.HasSpottedTarget()
                || !man.IsTakingFire()) return;
            result = SeesNow(man, Lying);
        }

        // Lying down he keeps his eyes to the front, instead of turning on the spot.
        public static void AfterLookAround(AiActorController man, ref bool result)
        {
            if (!result || man.actor == null) return;
            if (man.actor.stance == Actor.Stance.Prone || Now(aimUntil, Index(man))) result = false;
        }

        // ---------- Moving and shooting ----------

        // Someone who can't shoot anyway doesn't stop for it.
        // With a sniper rifle the game tells them to stop again every frame, for as long as they see
        // someone far off. A man the mutator sends somewhere would never get there. So this asks whether
        // he has somewhere to go, not whether he's moving: once stopped, he isn't.
        public static bool BeforeHalt(AiActorController man)
        {
            if (man.actor == null || man.actor.IsSeated() || man.actor.activeWeapon == null) return true;
            if (man.HasPath() && IsBeyond(man, GoingRound(man) ? KeepGoing : KeepWalking)
                && man.isDefaultMovementOverridden) return false;
            return !man.actor.activeWeapon.reloading && !man.actor.activeWeapon.isOverheating;
        }

        // The game lets nobody run who sees an enemy within 50 metres. So men going round walked right
        // where they should run, and everyone strolled to cover under fire. Now those two run. It also
        // makes a leader walk as soon as his men fall behind. The mutator sees to that itself, so a
        // leader it is moving runs as well, unless they're sneaking.
        public static void AfterSprint(AiActorController man, bool fleeing, bool atCorner, bool alert,
            bool slowUntilAlert, ref bool result)
        {
            if (!result && !atCorner && MayRun(man) && (GoingRound(man) ? IsBeyond(man, KeepGoing)
                : Leads(man) ? (alert || !slowUntilAlert) && IsBeyond(man, KeepWalking)
                : Ours(man) && man.IsMovingToCover() && man.IsTakingFire())) result = true;
            if (result && ShakenLevel(man) >= 0.3f && !fleeing) result = false;
            if (result && !fleeing && Ours(man) && !HasBlade(man) && !man.IsEnteringVehicle()
                && man.actor.closestEnemyDistance < Personal) result = false;
        }

        static bool Leads(AiActorController man)
        {
            return man.isDefaultMovementOverridden && man.squad != null && man.squad.Leader() == man
                && !man.IsStrafingTarget();
        }

        // The game's own reasons not to run, other than that enemy.
        static bool MayRun(AiActorController man)
        {
            return man.actor != null && !man.actor.IsSeated() && man.HasPath() && man.modifier.canSprint
                && !man.IsDeployingSmoke() && !man.IsHalted()
                && !man.IsMeleeCharging() && !man.actor.IsSwimming();
        }

        // Whether he can see his living target right now. Looks again a few times a second.
        static bool SeesTarget(AiActorController man, int index)
        {
            if (man.target == null || man.target.dead || !man.HasSpottedTarget()) return false;
            float passed = Time.time - lookedAt[index];
            if (passed > 0.15f || passed < 0f)
            {
                lookedAt[index] = Time.time;
                inSight[index] = Sees(man, EyesOf(man));
            }
            return inSight[index];
        }

        // The game follows an enemy with the gun even behind a wall. A man covering aims at the place
        // where the enemy went out of sight instead.
        public static void AfterAimPlace(AiActorController man, ref Vector3 result)
        {
            int index = Index(man);
            if (Now(aimUntil, index) && !man.actor.IsSeated() && !SeesTarget(man, index)) result = aimAt[index];
        }

        // The game finishes every burst, also when the enemy is long dead. Nobody shoots at a body.
        // Laying smoke and repairing work with the same trigger, and those go on.
        static bool IsOver(AiActorController man)
        {
            return man.target != null && man.target.dead && man.actor != null && !man.actor.IsSeated()
                && !man.IsDeployingSmoke() && !man.IsRepairing();
        }

        // Nobody shoots while crawling: he stops first.
        public static void AfterWantsToFire(AiActorController man, ref TimedAction noReload, ref bool result)
        {
            int index = Index(man);
            if (result && IsOver(man)) result = false;
            if (!result)
            {
                if (index < 0 || man.actor.IsSeated() || man.IsSprinting()) return;
                if (ModeOf(index) == FullAuto && holdUntil[index] > Time.time
                    && holdUntil[index] < Time.time + 1f && IsGun(man, true) && man.target != null
                    && SeesTarget(man, index))
                    result = true;                  // he keeps the trigger down a bit longer
                else if (Now(aimUntil, index) && CoversPlace(man, index))
                {
                    result = true;
                    noReload.Start();               // or the game fills his magazine after every round
                }
                return;
            }
            if (GoingRound(man) && man.IsMoving() && !man.IsTakingFire() && IsBeyond(man, Unnoticed))
            {
                result = false;
                return;
            }
            if (index >= 0 && ModeOf(index) == FullAuto) holdUntil[index] = Time.time + 0.7f;
            if (!Ours(man) || !man.Prone() || !man.IsMoving()) return;
            man.Halt(1f);
            result = false;
        }

        static bool IsGun(AiActorController man, bool auto)
        {
            Weapon weapon = man.actor.activeWeapon;
            return weapon != null && !weapon.IsMeleeWeapon() && !weapon.isBomb && !weapon.reloading
                && (!auto || weapon.configuration.auto);
        }

        // Covering fire: burst after burst at the enemy, or at the place where he was last seen.
        static bool CoversPlace(AiActorController man, int index)
        {
            if (man.IsMoving() || !IsGun(man, false)) return false;
            bool sees = SeesTarget(man, index);
            Vector3 to = (sees ? man.target.CenterPosition() : aimAt[index]) - man.actor.WeaponMuzzlePosition();
            if (!sees) man.LookAt(man.actor.Position() + to);
            if (to.sqrMagnitude < 9f || Vector3.Angle(man.FacingDirection(), to) > 4f) return false;
            float now = Time.time + index * 0.37f;      // so they don't all shoot at the same moment
            int how = ModeOf(index);
            if (!man.actor.activeWeapon.configuration.auto)
                return now % (how == Precise ? 0.6f : 0.4f) < 0.12f;     // one round at a time
            if (how == Precise) return now % 1f < 0.28f;                 // a machine gun: short bursts
            return how == FullAuto ? now % 1.5f < 1.15f : now % 0.95f < 0.5f;
        }

        // The first shots go wide for a beginner, and for anyone with bullets round his ears.
        public static void AfterFirstShots(AiActorController man, ref float result)
        {
            if (man.skill == AiActorController.SkillLevel.Beginner) result *= 1.5f;
            if (man.actor != null && !man.actor.IsSeated() && man.IsTakingFire()) result *= 1.25f;
            result *= 1f + ShakenLevel(man);
            if (ModeOf(Index(man)) == Precise) result *= 0.75f;
        }

        // How far a man's aim wanders. Low and still is steadier, lying down a bit less so than
        // crouching: he sees less. Under heavy fire it's all over the place.
        public static void AfterSwing(AiActorController man, ref float result)
        {
            if (man.actor == null || man.actor.IsSeated()) return;
            if (!man.IsMoving())
            {
                if (man.actor.stance == Actor.Stance.Crouch) result *= 0.7f;
                else if (man.actor.stance == Actor.Stance.Prone) result *= 0.85f;
            }
            else result *= 1.2f;                    // on the move: standing still to shoot pays off
            int how = ModeOf(Index(man));
            if (how == Precise) result *= 0.7f;
            else if (how == FullAuto) result *= 1.2f;
            result *= 1f + 2f * ShakenLevel(man);
        }

        // ---------- Places in a formation ----------

        // The game puts them where the formation says, even when that's in the water or next to the
        // bridge. Then closer to their leader.
        public static void AfterPlace(Squad squad, ref Vector3 result)
        {
            ActorController leader = squad.Leader();
            if (leader == null || leader.actor == null || leader.actor.IsSeated() || leader.actor.IsSwimming()) return;
            Vector3 from = leader.actor.Position();
            Vector3 wanted = result;
            for (float share = 1f; share > 0.2f; share -= 0.25f)
            {
                Vector3 place = Vector3.Lerp(from, wanted, share);
                if (!CanStandAt(from, place)) continue;
                if (share < 1f) result = place;
                return;
            }
            result = from;
        }

        // First from just over the leader's height, so indoors we don't find the roof or the floor
        // above. Beside the stairs, over an edge or up on something isn't a place for anyone.
        static bool CanStandAt(Vector3 from, Vector3 place)
        {
            Vector3 way = place - from;
            way.y = 0f;
            float most = Mathf.Max(1.6f, way.magnitude * 0.7f);
            RaycastHit hit;
            place.y = from.y;
            bool found = Physics.Raycast(place + Vector3.up * 1.6f, Vector3.down, out hit, 40f, Ground)
                && Mathf.Abs(from.y - hit.point.y) <= most;
            if (!found && !(Physics.Raycast(place + Vector3.up * (most + 1f), Vector3.down, out hit, 40f, Ground)
                && Mathf.Abs(from.y - hit.point.y) <= most)) return false;
            return !WaterLevel.IsInWater(hit.point + Vector3.up * 0.8f);
        }

        // The game tags what's under water in its network of paths, but hardly minds crossing it. In a
        // vehicle it has its own rules.
        public static void BeforeGoto(AiActorController man, Seeker seeker)
        {
            if (man.actor == null || man.actor.IsSeated() || seeker == null || seeker.tagPenalties == null
                || seeker.tagPenalties.Length <= WaterTag) return;
            seeker.tagPenalties[WaterTag] = WaterCost;
            int index = Index(man);
            bool stairs = index >= 0 && stairsUntil[index] > Time.time
                && stairsUntil[index] <= Time.time + LastsLong;
            seeker.tagPenalties[DropTag] = stairs ? DropCost : 0;
        }

        // Some maps have places where the game lets soldiers jump down, 60 metres on Glacier. For the
        // game that's the short way. This marks them, so the men who were told so take the stairs, a
        // ramp or the way round when that's not much further. Or else they jump, like everyone.
        public static void BeforeLink(PathfindingLink link)
        {
            if (link == null || link is Ladder || !link.oneWay || link.startNode == null || link.end == null) return;
            if (link.StartPosition().y - link.EndPosition().y > 2.5f) link.startNode.Tag = DropTag;
        }

        // ---------- Around vehicles ----------

        // A vehicle of their own side doesn't knock them down or hurt them.
        public static void AfterRammed(AiActorController man, Vehicle vehicle, ref bool result)
        {
            if (!result || vehicle == null || man.actor == null || !vehicle.HasDriver()) return;
            if (vehicle.Driver().team == man.actor.team) result = false;
        }

        const int Ground = 1;                       // the Default layer
        const float Radius = 0.35f, Height = 1.7f;
        static readonly Collider[] Touched = new Collider[32];

        // Where someone lands when he gets out: where the game wants, if there's room, or else the
        // closest free spot around the vehicle.
        public static void AfterExit(Seat seat, ref Vector3 result)
        {
            Vehicle vehicle = seat.vehicle;
            if (vehicle == null || vehicle is Helicopter || vehicle is Airplane) return;
            if (IsFree(result) && !WaterLevel.IsInWater(result + Vector3.up)) return;

            Vector3 middle = vehicle.transform.position;
            Vector3 first = result - middle;
            first.y = 0f;
            if (first.sqrMagnitude < 0.01f) first = vehicle.transform.right;
            first.Normalize();
            Vector3 wet = Vector3.zero;
            bool hasWet = false;
            float reach = Mathf.Max(vehicle.avoidanceRadius, 2f) + 4f;
            for (float distance = 1.5f; distance <= reach; distance += 0.75f)
                for (int step = 0; step < 12; step++)
                {
                    // 0, 30, -30, 60, -60 ... degrees: his own side first
                    float turn = (step + 1) / 2 * 30f * (step % 2 == 0 ? -1f : 1f);
                    Vector3 spot;
                    if (!Standing(middle + Quaternion.Euler(0f, turn, 0f) * first * distance, out spot)
                        || Physics.Linecast(middle + Vector3.up * 1.5f, spot + Vector3.up * 1.2f, Ground))
                        continue;
                    if (!WaterLevel.IsInWater(spot + Vector3.up))
                    {
                        result = spot;
                        return;
                    }
                    if (!hasWet) wet = spot;
                    hasWet = true;
                }
            if (hasWet) result = wet;               // a boat at sea: in the water, but not in the boat
        }

        static bool Standing(Vector3 place, out Vector3 spot)
        {
            RaycastHit hit;
            spot = place;
            if (!Physics.Raycast(place + Vector3.up * 2f, Vector3.down, out hit, 6f, Ground)) return false;
            spot = hit.point;
            return IsFree(spot);
        }

        // Nothing solid where he'd stand: no vehicle, no wall.
        static bool IsFree(Vector3 spot)
        {
            int count = Physics.OverlapCapsuleNonAlloc(spot + Vector3.up * (Radius + 0.15f),
                spot + Vector3.up * (Height - Radius), Radius, Touched, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
                if (Touched[i].gameObject.layer == 0 || Touched[i].GetComponentInParent<Vehicle>() != null)
                    return false;
            return true;
        }

        // ---------- Mistakes in the game itself ----------

        // He loses you just as he has recognised you, and picks a weapon for nobody.
        public static bool BeforeSwitch(Actor target)
        {
            return target != null;
        }

        // Your squad when everyone in it but you is gone: the game asks the first man what he's doing,
        // and there is none.
        public static bool BeforeSquadOrders(Squad squad)
        {
            return squad.aiMembers == null || ((ICollection)squad.aiMembers).Count > 0;
        }

        // A leader gets where he's going just after he left his squad: there's nobody to tell.
        public static void LeaderArrived(Squad squad)
        {
            if (squad != null) squad.OnLeaderPathDone();
        }

        // Something is destroyed before it was ever switched on, so nobody can be listening yet.
        public static void Died(ScriptEvent<DamageInfo> onDeath, DamageInfo info)
        {
            if (onDeath != null) onDeath.Invoke(info);
        }
    }
}
