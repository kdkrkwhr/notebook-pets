using UnityEngine;

namespace NoteBuddy.UnityGame
{
    public sealed class Main : MonoBehaviour
    {
        private void Awake()
        {
            Application.targetFrameRate = 60;
            gameObject.AddComponent<BirthScreen>();
        }
    }
}
