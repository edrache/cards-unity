using System;

namespace OsrDungeon
{
    /// <summary>
    /// A creature on fire: a meter that drains slowly while it stands and faster while it moves, so running puts
    /// the fire out. Catching fire again refills the meter; it never stacks above one catch.
    /// </summary>
    public sealed class BurnState
    {
        private readonly double catchAmount;
        private readonly double standingDrain;
        private readonly double movingDrain;

        /// <param name="catchAmount">Meter after catching fire.</param>
        /// <param name="standingDrain">Meter lost per second, always.</param>
        /// <param name="movingDrain">Meter lost per world unit moved, on top.</param>
        public BurnState(double catchAmount, double standingDrain, double movingDrain)
        {
            this.catchAmount = Math.Max(0.001, catchAmount);
            this.standingDrain = Math.Max(0, standingDrain);
            this.movingDrain = Math.Max(0, movingDrain);
        }

        public double Meter { get; private set; }
        public bool IsBurning => Meter > 0;

        /// <param name="extra">More to burn, such as oil on the feet.</param>
        public void Catch(double extra)
        {
            Meter = Math.Max(Meter, catchAmount + Math.Max(0, extra));
        }

        public void Tick(double deltaSeconds, double distanceMoved)
        {
            if (!IsBurning)
                return;

            Meter = Math.Max(0, Meter - standingDrain * Math.Max(0, deltaSeconds) - movingDrain * Math.Max(0, distanceMoved));
        }

        public void Extinguish()
        {
            Meter = 0;
        }
    }
}
