// Crimson Vigil 3D: starts the game in whatever scene is open. Press Play in any scene (the setup
// script also creates Assets/Scenes/Main.unity) and the whole game builds itself from code.
using UnityEngine;

namespace CrimsonVigil.View
{
    public static class Boot
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (Object.FindAnyObjectByType<GameRoot>()) return;
            var go = new GameObject("Crimson Vigil");
            go.AddComponent<GameRoot>();
        }
    }
}
