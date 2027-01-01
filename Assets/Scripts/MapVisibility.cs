using UnityEngine;

// Optional room override. Leave off for full camera range.
public sealed class MapVisibility : MonoBehaviour
{
    [Range(0,1)] public float ambientBrightness = 1;
    [Min(1)] public float darkRange = 8;
    [Min(1)] public float brightRange = 50;
    public float SightRange => Mathf.Lerp(darkRange, brightRange, ambientBrightness);
}
