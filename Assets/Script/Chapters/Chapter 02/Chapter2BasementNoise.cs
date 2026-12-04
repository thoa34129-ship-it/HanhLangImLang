using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public class Chapter2BasementNoise : MonoBehaviour
{
    [Header("Nguồn tiếng động ở góc kệ")]
    public AudioSource soundSource;
    public AudioClip noiseClip;

    [Header("Chờ hết câu suy nghĩ sau khi sửa điện")]
    [Min(0f)]
    public float delayAfterRepair = 8f;

    [TextArea(2, 4)]
    public string noiseThought =
        "Tiếng gì ở phía kệ kia vậy?";

    private Coroutine sequence;
    private bool started;

    private void Start()
    {
        var p = Chapter2Progress.Instance;

        if (p != null &&
            p.Step ==
                Chapter2Progress.StoryStep.WaitForBasementNoise)
        {
            PlayAfterRepair();
        }
    }

    public void PlayAfterRepair()
    {
        var p = Chapter2Progress.Instance;

        if (!Application.isPlaying ||
            started ||
            p == null ||
            p.Step !=
                Chapter2Progress.StoryStep.WaitForBasementNoise)
        {
            return;
        }

        started = true;
        sequence = StartCoroutine(PlaySequence());
    }

    private IEnumerator PlaySequence()
    {
        if (!Chapter2Progress.Instance.HasHeardBasementNoise)
            yield return PauseClock.WaitRealtime(delayAfterRepair);

        while (StoryStillWaiting())
        {
            var player = ApartmentSceneTraveller.Instance;

            if (!PauseMenuController.InputBlocked &&
                !Chapter1Continue.IsLoading &&
                !NPCDialogue.AnyDialogueActive &&
                player != null &&
                !player.IsTravelling)
            {
                break;
            }

            yield return null;
        }

        if (!StoryStillWaiting())
        {
            sequence = null;
            yield break;
        }

        if (!Chapter2Progress.Instance.HasHeardBasementNoise)
        {
        if (soundSource != null && noiseClip != null)
        {
            soundSource.PlayOneShot(noiseClip);
        }
        else
        {
            Debug.LogWarning(
                "Tiếng động góc hầm: chưa gắn AudioSource hoặc clip.",
                this);
        }

        Chapter2Progress.Instance.MarkBasementNoiseHeard();
        }
        yield return PauseClock.WaitRealtime(0.4f);

        while (StoryStillWaiting())
        {
            var dialogue = OpeningGuidance.Instance;
            var player = ApartmentSceneTraveller.Instance;

            if (!PauseMenuController.InputBlocked &&
                !Chapter1Continue.IsLoading &&
                !NPCDialogue.AnyDialogueActive &&
                player != null &&
                !player.IsTravelling &&
                dialogue != null &&
                dialogue.TryShowThought(noiseThought, 4f))
            {
                Chapter2Progress.Instance
                    .BeginBasementNoiseInvestigation();

                break;
            }

            yield return null;
        }

        sequence = null;
    }

    private bool StoryStillWaiting()
    {
        var p = Chapter2Progress.Instance;

        return p != null &&
            p.Step ==
                Chapter2Progress.StoryStep.WaitForBasementNoise;
    }

    public void OnGalinaBoxOpened()
    {
        if (!Application.isPlaying)
            return;

        var p = Chapter2Progress.Instance;

        if (p == null)
            return;

        p.MarkGalinaBoxOpened();

        if (p.Step !=
            Chapter2Progress.StoryStep.ReadGalinaLedger)
        {
            return;
        }

        if (sequence != null)
            StopCoroutine(sequence);

        sequence = null;
    }
}