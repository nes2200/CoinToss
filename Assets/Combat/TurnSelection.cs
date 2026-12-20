using System.Collections.Generic;

namespace CoinToss
{
    // Slot indices remain stable when the player changes the toss order.
    internal sealed class TurnSelection
    {
        private readonly CoinBattle battle;
        private readonly RunCharacter character;
        private readonly List<int> order = new(CoinBattle.Picks);
        private readonly Dictionary<int, bool> fateFaces = new();

        public int Count => order.Count;
        public int FixedCount => fateFaces.Count;
        public bool PickingFate { get; private set; }
        public bool PickingPeek { get; private set; }
        public bool Betting { get; private set; }
        public bool StandFirst { get; private set; }
        public int DialogSlot { get; private set; }
        public bool CanRoll => !PickingFate && !PickingPeek;
        public bool CanToggleFate => battle.CanUseFate && !Betting && !PickingPeek;
        public bool CanStand => CanRoll && (Count == 0 || !FixedFace(order[0]).HasValue);

        public TurnSelection(CoinBattle battle, RunCharacter character)
        {
            this.battle = battle;
            this.character = character;
        }

        public void Reset()
        {
            order.Clear();
            fateFaces.Clear();
            PickingFate = PickingPeek = Betting = false;
            // A turn skipped without tossing keeps the next-coin stance armed.
        }

        public int IndexOf(int slot) => order.IndexOf(slot);
        public bool CanSelect(int slot) => slot >= 0 && slot < battle.Hand.Count &&
            (Count < CoinBattle.Picks || order.Contains(slot));

        public bool? FixedFace(int slot)
        {
            if (slot == battle.PeekSlot) return battle.PeekHeads;
            return fateFaces.TryGetValue(slot, out bool heads) ? heads : (bool?)null;
        }

        private void UpdateStance()
        {
            if (Count > 0 && FixedFace(order[0]).HasValue) StandFirst = false;
        }

        public void ToggleCoin(int slot)
        {
            if (!CanRoll || !CanSelect(slot) || slot == battle.PeekSlot) return;
            if (order.Remove(slot))
            {
                Betting = false;
                fateFaces.Remove(slot);
            }
            else order.Add(slot);
            UpdateStance();
        }

        public void ToggleStand()
        {
            if (CanStand) StandFirst = !StandFirst;
        }

        public void ToggleFate()
        {
            if (!CanToggleFate) return;
            if (PickingFate) PickingFate = false;
            else if (FixedCount > 0) fateFaces.Clear();
            else PickingFate = true;
        }

        public bool TryOpenFace(int slot)
        {
            if (!PickingFate || !CanSelect(slot) || FixedFace(slot).HasValue) return false;
            DialogSlot = slot;
            return true;
        }

        public void ChooseFace(bool? heads)
        {
            if (!PickingFate) return;
            if (heads.HasValue)
            {
                fateFaces[DialogSlot] = heads.Value;
                if (!order.Contains(DialogSlot)) order.Add(DialogSlot);
                UpdateStance();
            }
            PickingFate = false;
        }

        public bool CanActivateAbility
        {
            get
            {
                if (PickingFate || character == RunCharacter.Traveler) return false;
                if (character == RunCharacter.Debtor) return FixedCount == 1 && battle.CanFixPair;
                if (FixedCount > 0) return false;
                return character == RunCharacter.Gambler ? Count == 2 : battle.CanPeek;
            }
        }

        public void ToggleAbility()
        {
            if (!CanActivateAbility) return;
            if (character == RunCharacter.Gambler) Betting = !Betting;
            else if (character == RunCharacter.Trickster) PickingPeek = !PickingPeek;
            else PickingFate = true;
        }

        public bool TryPeek(int slot)
        {
            if (!PickingPeek || !CanSelect(slot) || FixedCount > 0 || !battle.TryPeek(slot)) return false;
            PickingPeek = false;
            if (!order.Contains(slot)) order.Add(slot);
            UpdateStance();
            return true;
        }

        public TossResult[] Commit()
        {
            var results = battle.Commit(order, fateFaces, Betting, StandFirst);
            if (results.Length > 0) StandFirst = false;
            fateFaces.Clear();
            return results;
        }
    }
}
