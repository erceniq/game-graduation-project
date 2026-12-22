using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HUMAN.Core
{
    public class SceneSwitchOnKey : MonoBehaviour
    {
        [SerializeField] private string targetSceneName = "gg";

        private void Update()
        {
            bool pressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame)
            {
                pressed = true;
            }
#else
            if (Input.GetKeyDown(KeyCode.P))
            {
                pressed = true;
            }
#endif
            if (pressed && !string.IsNullOrEmpty(targetSceneName))
            {
                SceneManager.LoadScene(targetSceneName);
            }
        }
    }
}
