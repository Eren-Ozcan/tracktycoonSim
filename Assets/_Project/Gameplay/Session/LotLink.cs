using System;
using System.Linq;
using TrackTycoon.Core.Building;
using TrackTycoon.Core.Day;
using TrackTycoon.Core.Track;
using TrackTycoon.Gameplay.Building;
using TrackTycoon.Gameplay.Karts;
using TrackTycoon.Gameplay.Track;
using Unity.Netcode;
using UnityEngine;

namespace TrackTycoon.Gameplay.Session
{
    /// <summary>
    /// The one door for everything a player wants. On the host a request is decided at once; from the other
    /// players it travels to the host, which works out by itself who asks and checks everything again. What
    /// came of it is seen on the lot; a refusal is also answered.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LotMirror))]
    public sealed class LotLink : NetworkBehaviour
    {
        /// <summary>From the middle of a cell to its corner, in cells: how far a piece lands from where the player looks.</summary>
        const float HalfDiagonal = 0.71f;
        const float SecondsToRead = 2f;

        LotSession lot;
        float answeredAt = float.NegativeInfinity;

        /// <summary>True while the host has not answered the last request; until then nothing new is sent.</summary>
        public bool IsWaiting { get; private set; }

        /// <summary>What the host said to the last request.</summary>
        public BuildRefusal LastAnswer { get; private set; }

        /// <summary>A refusal that came from another computer just now; the player could not know it beforehand.</summary>
        public BuildRefusal RecentRefusal => !IsServer && Time.unscaledTime - answeredAt < SecondsToRead ? LastAnswer : BuildRefusal.None;

        BuildSite Site => lot.Site;
        float Tolerance => lot.Settings.ReachTolerance;

        public override void OnNetworkSpawn()
        {
            lot = LotSession.Of(NetworkManager);
            if (lot != null)
            {
                lot.Enter(this);
            }
        }

        public void Use(Usable thing)
        {
            int number = lot.Usables.ToList().IndexOf(thing);
            int look = thing.Look;
            Ask(who => Use(who, number, look), () => UseRpc(number, look));
        }

        public void Take(TrackPiece piece)
        {
            int number = Site.NumberOf(piece);
            Ask(who => Take(who, number), () => TakeRpc(number));
        }

        public void Fit(GridCell cell, int quarterTurns)
        {
            Ask(who => Fit(who, cell, quarterTurns), () => FitRpc(cell.X, cell.Z, quarterTurns));
        }

        /// <summary>Lays the carried piece down with its middle at this spot.</summary>
        public void PutDown(Vector3 position, float yaw)
        {
            Ask(who => PutDown(who, position, yaw), () => PutDownRpc(position, yaw));
        }

        /// <summary>Takes a fitted barrier off its corner.</summary>
        public void TakeOff(Barrier barrier)
        {
            int number = Site.NumberOf(barrier);
            Ask(who => TakeOff(who, number), () => TakeOffRpc(number));
        }

        /// <summary>Ties a broken kart to the rope in the hands.</summary>
        public void Tow(int kart) => Ask(who => Tow(who, kart), () => TowRpc(kart));

        /// <summary>Unties the kart on the rope and leaves it where it is.</summary>
        public void LetGo() => Ask(LetGo, () => LetGoRpc());

        /// <summary>Buys something from the order screen, from anywhere on the lot. It comes with the truck like everything else.</summary>
        public void Order(Goods goods, TrackPieceType type = default)
        {
            Ask(who => lot.Day.RequestOrder(goods, type), () => OrderRpc(goods, type));
        }

        public void ExitKart()
        {
            if (IsServer)
            {
                lot.PlayerKart.RequestExit(lot.PlayerOf(NetworkManager.LocalClientId).Number);
            }
            else
            {
                ExitKartRpc();
            }
        }

        void Ask(Func<PlayerBody, BuildRefusal> decide, Action send)
        {
            if (IsServer)
            {
                LastAnswer = Decide(NetworkManager.LocalClientId, decide);
            }
            else if (!IsWaiting)
            {
                IsWaiting = true;
                send();
            }
        }

        [Rpc(SendTo.Server)]
        internal void UseRpc(int thing, int look, RpcParams from = default) => Reply(from, who => Use(who, thing, look));

        [Rpc(SendTo.Server)]
        internal void TakeRpc(int piece, RpcParams from = default) => Reply(from, who => Take(who, piece));

        [Rpc(SendTo.Server)]
        internal void FitRpc(int x, int z, int quarterTurns, RpcParams from = default) => Reply(from, who => Fit(who, new GridCell(x, z), quarterTurns));

        [Rpc(SendTo.Server)]
        internal void PutDownRpc(Vector3 position, float yaw, RpcParams from = default) => Reply(from, who => PutDown(who, position, yaw));

        [Rpc(SendTo.Server)]
        internal void TakeOffRpc(int barrier, RpcParams from = default) => Reply(from, who => TakeOff(who, barrier));

        [Rpc(SendTo.Server)]
        internal void TowRpc(int kart, RpcParams from = default) => Reply(from, who => Tow(who, kart));

        [Rpc(SendTo.Server)]
        internal void OrderRpc(Goods goods, TrackPieceType type, RpcParams from = default) => Reply(from, who => lot.Day.RequestOrder(goods, type));

        [Rpc(SendTo.Server)]
        internal void LetGoRpc(RpcParams from = default) => Reply(from, LetGo);

        [Rpc(SendTo.Server)]
        void ExitKartRpc(RpcParams from = default)
        {
            PlayerBody who = lot.PlayerOf(from.Receive.SenderClientId);
            if (who != null)
            {
                lot.PlayerKart.RequestExit(who.Number);
            }
        }

        /// <summary>The network says who sent it. Nothing in a request says for whom it is, so nobody can ask for another.</summary>
        void Reply(RpcParams from, Func<PlayerBody, BuildRefusal> decide)
        {
            ulong sender = from.Receive.SenderClientId;
            AnswerRpc(Decide(sender, decide), RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        void AnswerRpc(BuildRefusal refusal, RpcParams to = default)
        {
            IsWaiting = false;
            LastAnswer = refusal;
            answeredAt = Time.unscaledTime;
        }

        BuildRefusal Decide(ulong client, Func<PlayerBody, BuildRefusal> decide)
        {
            PlayerBody who = lot.PlayerOf(client);
            if (who == null)
            {
                return BuildRefusal.Outdated;
            }

            // Whoever sits in the kart has no hands free, and their body stands somewhere else.
            return lot.PlayerKart.Rider == who.Number ? BuildRefusal.KartInUse : decide(who);
        }

        BuildRefusal Use(PlayerBody who, int number, int look)
        {
            if (number < 0 || number >= lot.Usables.Count || !lot.Usables[number].isActiveAndEnabled || lot.Usables[number].Look != look)
            {
                return BuildRefusal.Outdated;
            }

            Usable thing = lot.Usables[number];
            return CanReach(who, thing) ? thing.Use(who.Number) : BuildRefusal.TooFar;
        }

        BuildRefusal Take(PlayerBody who, int number)
        {
            TrackPiece piece = Site.PieceAt(number);
            if (piece == null)
            {
                return BuildRefusal.Outdated;
            }

            BuildRefusal refusal = Site.CanTake(who.Number, piece);
            if (refusal != BuildRefusal.None)
            {
                return refusal;
            }

            return CanReach(who, piece) ? Site.RequestTake(who.Number, piece, who.Hands) : BuildRefusal.TooFar;
        }

        BuildRefusal Fit(PlayerBody who, GridCell cell, int quarterTurns)
        {
            bool isBarrier = Site.CarriesBarrier(who.Number);
            TrackPiece piece = Site.CarriedBy(who.Number);
            if (piece == null && !isBarrier)
            {
                return BuildRefusal.HandsEmpty;
            }

            TrackPoint middle = TrackPoint.CentreOf(cell);
            if (!isBarrier)
            {
                middle += TrackSite.MiddleOf(piece.Type).Rotated(QuarterTurns.Normalize(quarterTurns));
            }

            Vector3 place = Site.transform.TransformPoint(new Vector3(middle.X, 0f, middle.Z));
            if (!IsWithin(who, place, Site.Settings.FitReach + HalfDiagonal * TrackGrid.CellSize))
            {
                return BuildRefusal.TooFar;
            }

            return isBarrier ? Site.RequestFitBarrier(who.Number, cell) : Site.RequestFit(who.Number, cell, quarterTurns);
        }

        BuildRefusal TakeOff(PlayerBody who, int number)
        {
            Barrier barrier = Site.BarrierWithNumber(number);
            BuildRefusal refusal = Site.CanTakeOff(who.Number, barrier);
            if (refusal != BuildRefusal.None)
            {
                return refusal;
            }

            return CanReach(who, barrier) ? Site.RequestTakeOff(who.Number, number) : BuildRefusal.TooFar;
        }

        BuildRefusal Tow(PlayerBody who, int number)
        {
            Kart kart = lot.Day.Fleet.Find(number);
            if (kart == null)
            {
                return BuildRefusal.Outdated;
            }

            BuildRefusal refusal = lot.Day.Workshop.CanTow(who.Number, number);
            if (refusal != BuildRefusal.None)
            {
                return refusal;
            }

            return CanReach(who, kart) ? lot.Day.Workshop.RequestTow(who.Number, number) : BuildRefusal.TooFar;
        }

        BuildRefusal LetGo(PlayerBody who) => lot.Day.Workshop.RequestLetGo(who.Number);

        BuildRefusal PutDown(PlayerBody who, Vector3 position, float yaw)
        {
            position.y = Site.transform.position.y;
            if (!float.IsFinite(yaw) || !IsWithin(who, position, Site.Settings.PutDownDistance))
            {
                return BuildRefusal.TooFar;
            }

            return Site.RequestPutDown(who.Number, position, Mathf.Repeat(yaw, 360f));
        }

        bool CanReach(PlayerBody who, Component thing)
        {
            float reach = Site.Settings.TakeReach + Tolerance;
            return thing.GetComponentsInChildren<Collider>().Any(part => part.enabled && part.bounds.SqrDistance(who.EyePosition) <= reach * reach);
        }

        /// <summary>Along the ground. Also false for a place that is not a number.</summary>
        bool IsWithin(PlayerBody who, Vector3 place, float reach)
        {
            Vector3 way = place - who.transform.position;
            return new Vector2(way.x, way.z).magnitude <= reach + Tolerance;
        }
    }
}
