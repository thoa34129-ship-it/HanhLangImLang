using UnityEngine;

[RequireComponent(typeof(Camera))]
[DisallowMultipleComponent]
public sealed class GameBrightness : MonoBehaviour
{
    private Material correction;

    internal static Material CreateCorrection()
    {
        var shader = Resources.Load<Shader>("UI/SettingsBrightness");
        return shader != null && shader.isSupported
            ? new Material(shader) { hideFlags = HideFlags.DontSave } : null;
    }

    private void Awake()
    {
        GameSettings.BrightnessChanged += Refresh;
        Refresh();
    }

    private void Refresh() => enabled = Mathf.Abs(GameSettings.Brightness) > .001f;

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (Mathf.Abs(GameSettings.Brightness) > .001f)
        {
            if (correction == null) correction = CreateCorrection();
            if (correction != null)
            {
                correction.SetFloat("_Exposure", GameSettings.Brightness);
                Graphics.Blit(source, destination, correction);
                return;
            }
        }
        Graphics.Blit(source, destination);
    }

    private void OnDestroy()
    {
        GameSettings.BrightnessChanged -= Refresh;
        if (correction != null) Destroy(correction);
    }
}
