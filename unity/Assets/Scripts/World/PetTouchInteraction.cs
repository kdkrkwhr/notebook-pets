using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // The surface under the press owns this gesture until release. A rub that
    // wanders off the buddy can never turn into a floor click or camera orbit.
    internal sealed class PetTouchInteraction
    {
        private bool onPet, rubbed, leftPet;
        private Vector2 previous, start;
        private float travel, began;
        public bool Pressed { get; private set; }
        public bool Orbiting { get; private set; }
        public Vector2 Delta => previous - start;

        public void Press(Vector2 point, bool hitPet)
        {
            start = previous = point;
            travel = 0;
            began = Time.unscaledTime;
            Pressed = true;
            onPet = hitPet;
            Orbiting = rubbed = leftPet = false;
        }

        public bool Move(Vector2 point, bool hitPet)
        {
            if (!Pressed) return false;
            if (onPet)
            {
                if (hitPet)
                {
                    travel += (point - previous).magnitude;
                    rubbed |= travel >= 14 && Time.unscaledTime - began >= .09f;
                }
                else if ((point - start).sqrMagnitude > 100) leftPet = true;
            }
            previous = point;
            if (!onPet && Delta.sqrMagnitude > 36) Orbiting = true;
            return rubbed;
        }

        public bool Release(bool hitPet, out bool floorClick)
        {
            floorClick = Pressed && !onPet && !Orbiting;
            bool petting = Pressed && onPet && hitPet && (!leftPet || rubbed);
            Clear();
            return petting;
        }

        public void Clear()
        {
            Pressed = Orbiting = false;
        }
    }
}
