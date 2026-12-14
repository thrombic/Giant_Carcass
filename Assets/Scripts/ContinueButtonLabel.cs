using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Attach to the New Game button in your StartMenu scene.
public class ContinueButtonLabel : MonoBehaviour
{
    [SerializeField] private string continueText = "Continue";

    private void Start()
    {
        // No save: leave the button as "New Game".
        if (SaveSystem.Load() == null) return;

        // Works with either TextMeshPro or legacy UI Text.
        TMP_Text tmpLabel = GetComponentInChildren<TMP_Text>(true);
        if (tmpLabel != null)
        {
            tmpLabel.text = continueText;
            return;
        }

        Text label = GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.text = continueText;
            return;
        }

        Debug.LogWarning("ContinueButtonLabel: no text found on this button. Is the label an image?");
    }
}
