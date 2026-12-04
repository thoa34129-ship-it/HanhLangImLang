using System.Collections;
using UnityEngine;

public abstract class ChapterStoryReader : ChapterStoryInteraction
{
    [SerializeField] private string title;
    [SerializeField, TextArea(3, 11)] private string content;
    [SerializeField] private Transform liftedProp;
    [SerializeField] private Transform propGrip;
    [SerializeField] private bool gripIsFingerContact;
    [SerializeField] private Vector3 heldOffset = new Vector3(-.045f, .05f, .50f);
    [SerializeField, Min(.1f)] private float heldScale = 1f;
    [SerializeField, Min(0f)] private float readingIntensity = .43f;

    private PlayerLedgerLeftHandPose leftHand;
    private Vector3 propRestPosition;
    private Quaternion propRestRotation;
    private Vector3 propRestScale;
    private bool ownsCue;
    private bool propMoved;
    private Light readingLight;
    private bool cancelled;

    protected Transform LiftedProp => liftedProp;
    protected virtual bool CanCancel => false;
    protected virtual bool StowAfterReading => false;
    protected virtual string ContinuePrompt => "[E / Space] Tiếp tục";
    protected virtual string ReadContent(Chapter2Progress story) => content;

    protected override IEnumerator Present(ApartmentSceneTraveller player, Chapter2Progress story,
        System.Action<bool> complete)
    {
        if (!Guidance.BlocksWorldInteraction) Guidance.HideCue();
        if (liftedProp != null) yield return LiftProp(player);

        bool firstPage = false;
        yield return ReadPage(ReadContent(story), title, result => firstPage = result, ContinuePrompt,
            CanCancel ? ConfirmOrCancel : null);
        firstPage &= !cancelled;
        cancelled = false;
        bool followUp = false;
        if (firstPage) yield return PresentFollowUp(result => followUp = result);

        if (propMoved && liftedProp != null)
        {
            var parent = liftedProp.parent;
            var position = parent != null ? parent.TransformPoint(propRestPosition) : propRestPosition;
            var rotation = parent != null ? parent.rotation * propRestRotation : propRestRotation;
            if (firstPage && followUp && StowAfterReading)
            {
                var view = player.PlayerCamera.transform;
                position = view.position + view.rotation * new Vector3(-.25f, -.47f, .38f);
            }
            yield return MoveProp(position, rotation, propRestScale);
        }
        complete(firstPage && followUp);
    }

    protected IEnumerator ReadPage(string lines, string speaker, System.Action<bool> complete,
        string continuePrompt = "[E / Space] Tiếp tục", System.Func<bool> takeAdvance = null)
    {
        bool shown = false;
        yield return Chapter2EvidenceReadingCue.Show(Guidance, lines, owned =>
        {
            ownsCue = owned;
            shown |= owned;
        }, speaker, takeAdvance, continuePrompt);
        complete(shown && Guidance != null && Guidance.isActiveAndEnabled);
    }

    protected virtual IEnumerator PresentFollowUp(System.Action<bool> complete)
    {
        complete(true);
        yield break;
    }

    private bool ConfirmOrCancel()
    {
        cancelled |= Input.GetKeyDown(KeyCode.Q);
        return cancelled || Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Space);
    }

    private IEnumerator LiftProp(ApartmentSceneTraveller player)
    {
        propRestPosition = liftedProp.localPosition;
        propRestRotation = liftedProp.localRotation;
        propRestScale = liftedProp.localScale;
        propMoved = true;
        if (propGrip != null)
        {
            leftHand = player.GetComponent<PlayerLedgerLeftHandPose>();
            if (leftHand == null) leftHand = player.gameObject.AddComponent<PlayerLedgerLeftHandPose>();
            leftHand.SetTarget(propGrip, true, gripIsFingerContact);
        }

        var view = player.PlayerCamera.transform;
        Vector3 inHand = view.position + view.rotation * heldOffset;
        yield return MoveProp(inHand, view.rotation, propRestScale * heldScale);

        var lighting = new GameObject("Evidence reading light");
        lighting.transform.SetParent(view, false);
        readingLight = lighting.AddComponent<Light>();
        readingLight.type = LightType.Spot;
        readingLight.range = .97f;
        readingLight.spotAngle = gripIsFingerContact ? 70f : 53f;
        if (gripIsFingerContact) readingLight.innerSpotAngle = 55f;
        readingLight.intensity = readingIntensity;
        readingLight.color = new Color(1f, .93f, .82f);
    }

    private IEnumerator MoveProp(Vector3 position, Quaternion rotation, Vector3 scale)
    {
        const float duration = .37f;
        Vector3 startPosition = liftedProp.position;
        Quaternion startRotation = liftedProp.rotation;
        Vector3 startScale = liftedProp.localScale;
        float elapsed = 0f;
        while (elapsed < duration && liftedProp != null)
        {
            elapsed += PauseClock.DeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            liftedProp.SetPositionAndRotation(Vector3.Lerp(startPosition, position, t),
                Quaternion.Slerp(startRotation, rotation, t));
            liftedProp.localScale = Vector3.Lerp(startScale, scale, t);
            yield return null;
        }
    }

    protected override void RestorePresentation()
    {
        if (ownsCue && Guidance != null) Guidance.HideCue();
        ownsCue = false;
        cancelled = false;
        if (readingLight != null) Destroy(readingLight.gameObject);
        readingLight = null;
        if (propMoved && liftedProp != null)
        {
            liftedProp.localPosition = propRestPosition;
            liftedProp.localRotation = propRestRotation;
            liftedProp.localScale = propRestScale;
        }
        propMoved = false;
        if (leftHand != null) leftHand.SetTarget(null);
        leftHand = null;
    }
}
