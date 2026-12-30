// Squad Tactics Advanced AI: changes how the game's own AI soldiers fight. Infantry only, both teams.
//
// Patcher.cs moves this into a copy of the game's Assembly-CSharp.dll, one file, and calls it from
// there. So it has to stay one class, without lambdas or try and catch. It needs no BepInEx, and works with or without the Squad Tactics mutator. Soldiers the mutator is moving right now, and
// the ones following you, are left alone where it matters.
//
// The list of things worth changing was inspired by PAIO+ by Panchuet. The code is our own.

using Lua;
using Pathfinding;
using UnityEngine;

namespace SquadTacticsAI
{
    public static class Hooks
    {
        public const string Version = "0.1.0";

        const float LieFrom = 120f;                 // metres; the patcher puts the same in the game
        const float CoverRange = 100f;              // they look for cover from an enemy this close, metres
        const float Personal = 5f;                  // closer than this nobody runs past an enemy
        const float Hide = 1.5f, HideHurt = 0.5f;   // heads down until this much is left of "taking fire"
        const float Hurt = 40f;                     // health below this counts as hurt
        const int WaterTag = 3, WaterCost = 150000; // the patcher checks the tag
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

        // ---------- Together with the mutator ----------

        // The mutator marks the men of a flanking group, in a value only pilots use. The game sets
        // that anew whenever someone sits down. It's this, minus the direction of the enemy in degrees.
        const float Mark = -8000f;
        const float KeepGoing = 25f;                // they only stop to shoot at enemies this close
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
            if (result || !Ours(man) || !man.IsTakingFire() || man.RecentlyFired(0.2f)) return;
            if (takingFire.Remaining() > (man.actor.health < Hurt ? HideHurt : Hide)) result = true;
        }

        // ---------- Stances ----------

        // Crouching is good, unless all he sees then is the wall in front of him.
        public static void AfterCrouch(AiActorController man, ref bool result)
        {
            if (!result || !Ours(man) || man.InCover()) return;
            if (HasBlade(man)) result = false;
            else if (man.target != null && man.HasSpottedTarget() && !man.IsMoving() && !man.IsTakingFire()
                && !Sees(man, Crouched) && Sees(man, Stand)) result = false;
        }

        // Lying down is for long range in the open. Not for cover, and not on the way there.
        public static void AfterProne(AiActorController man, bool hasPath, bool inTown, float distance,
            ref bool result)
        {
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
            result = Sees(man, Lying);
        }

        // Lying down he keeps his eyes to the front, instead of turning on the spot.
        public static void AfterLookAround(AiActorController man, ref bool result)
        {
            if (result && man.actor != null && man.actor.stance == Actor.Stance.Prone) result = false;
        }

        // ---------- Moving and shooting ----------

        // Someone who can't shoot anyway doesn't stop for it.
        public static bool BeforeHalt(AiActorController man)
        {
            if (man.actor == null || man.actor.IsSeated() || man.actor.activeWeapon == null) return true;
            if (GoingRound(man) && man.IsMoving() && IsBeyond(man, KeepGoing)) return false;
            return !man.actor.activeWeapon.reloading && !man.actor.activeWeapon.isOverheating;
        }

        public static void AfterSprint(AiActorController man, bool fleeing, ref bool result)
        {
            if (result && !fleeing && Ours(man) && !HasBlade(man) && !man.IsEnteringVehicle()
                && man.actor.closestEnemyDistance < Personal) result = false;
        }

        // Nobody shoots while crawling: he stops first.
        public static void AfterWantsToFire(AiActorController man, ref bool result)
        {
            if (!result) return;
            if (GoingRound(man) && man.IsMoving() && !man.IsTakingFire() && IsBeyond(man, Unnoticed))
            {
                result = false;
                return;
            }
            if (!Ours(man) || !man.Prone() || !man.IsMoving()) return;
            man.Halt(1f);
            result = false;
        }

        // The first shots go wide for a beginner, and for anyone with bullets round his ears.
        public static void AfterFirstShots(AiActorController man, ref float result)
        {
            if (man.skill == AiActorController.SkillLevel.Beginner) result *= 1.5f;
            if (man.actor != null && !man.actor.IsSeated() && man.IsTakingFire()) result *= 1.25f;
        }

        // The game tags what's under water in its network of paths, but hardly minds crossing it. In a
        // vehicle it has its own rules.
        public static void BeforeGoto(AiActorController man, Seeker seeker)
        {
            if (man.actor == null || man.actor.IsSeated() || seeker == null || seeker.tagPenalties == null
                || seeker.tagPenalties.Length <= WaterTag) return;
            seeker.tagPenalties[WaterTag] = WaterCost;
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

        // Something is destroyed before it was ever switched on, so nobody can be listening yet.
        public static void Died(ScriptEvent<DamageInfo> onDeath, DamageInfo info)
        {
            if (onDeath != null) onDeath.Invoke(info);
        }
    }
}
