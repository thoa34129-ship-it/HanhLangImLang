using System;
using System.Collections;
using UnityEngine;

// Call only while the owning reader holds player controls.
// Ownership callback lets OnDisable on either reader clean up the shared UI.
public static class Chapter2EvidenceReadingCue
{
    public static IEnumerator Show(OpeningGuidance guidance, string content,
        Action<bool> ownership, string speaker = "LÂM", Func<bool> takeAdvance = null,
        string continuePrompt = "[E / Space] Tiếp tục"
    )
    {
        if (guidance == null || string.IsNullOrWhiteSpace(content) ||
            !guidance.TryShowThought(content, 4f, false, true)) yield break;

        ownership(true);
        guidance.speakerText.text = speaker;
        guidance.cueText.ForceMeshUpdate();
        int total = guidance.cueText.textInfo.characterCount;
        float visible = 0f;
        float acceptAt = Time.unscaledTime + 0.25f;
        while (guidance != null && guidance.isActiveAndEnabled)
        {
            if (!PauseMenuController.InputBlocked && Time.timeScale > 0f)
            {
                visible = Mathf.Min(total, visible + Time.deltaTime * 40f);
                bool typing = visible < total;
                guidance.UpdateThoughtReveal(Mathf.FloorToInt(visible), typing);
                if (guidance.continueHint != null)
                    guidance.continueHint.text = typing ?
                        "[E / Space] Hiện hết chữ" : continuePrompt;

                if (Time.unscaledTime >= acceptAt && (takeAdvance != null ? takeAdvance() :
                    Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space)))
                {
                    PlayerInteractor.ConsumeThisFrame();
                    acceptAt = Time.unscaledTime + 0.2f;
                    if (typing) visible = total;
                    else break;
                }
            }
            yield return null;
        }
        if (guidance != null) guidance.HideCue();
        ownership(false);
        PlayerInteractor.ConsumeThisFrame();
    }
}
