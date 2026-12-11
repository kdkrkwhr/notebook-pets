using UnityEngine;

namespace NoteBuddy.UnityGame
{
    // Visual timers belong to this actor. They never queue a care, combat or reward request.
    internal sealed class InteractionJuiceController : MonoBehaviour
    {
        internal const float HitDuration=.12f;
        internal const float MealSpinDuration=.78f;
        private RecipeBuddy spinning;
        private float elapsed;

        internal static int BiteStage(float t) => Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(t)*3f+.5f),0,3);

        internal void CelebrateMeal(RecipeBuddy buddy)
        {
            ResetSpin();
            spinning=buddy;elapsed=0;
        }

        internal void Advance(float dt)
        {
            if(!spinning) return;
            elapsed+=dt;
            float t=Mathf.Clamp01(elapsed/MealSpinDuration);
            spinning.SetPresentation(0,360f*Mathf.SmoothStep(0,1,t));
            if(t>=1) ResetSpin();
        }
        internal void ResetSpin()
        {
            if(spinning) spinning.SetPresentation(0,0);
            spinning=null;
        }
        private void OnDisable() => ResetSpin();
    }
}
