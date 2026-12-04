using UnityEngine;

namespace Flowstate.Skating
{
    public sealed class SkateCombo
    {
        public int Points { get; private set; }
        public int Multiplier { get; private set; }
        public int Total { get; private set; }
        int previousAction = -1, groundTicks;

        public void Add(int points, int action)
        {
            if (points <= 0) return;
            if (action != previousAction) Multiplier = Mathf.Min(8, Multiplier + 1);
            Points += points;
            previousAction = action;
            groundTicks = 0;
        }

        public void Tick(bool rolling, int frequency)
        {
            if (!rolling || Points == 0) groundTicks = 0;
            else if (++groundTicks >= Mathf.CeilToInt(frequency * 0.8f)) Bank();
        }

        public void Bank()
        {
            Total += Points * Multiplier;
            Drop();
        }

        public void Drop()
        {
            Points = Multiplier = groundTicks = 0;
            previousAction = -1;
        }
    }
}
