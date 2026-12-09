using System.Collections;
using UnityEngine;

public class HitGifPlayer : MonoBehaviour
{
    [SerializeField] private AnimationClip animationClip;

    private IEnumerator Start()
    {
        if (animationClip == null)
        {
            Debug.LogWarning("Assign an Animation Clip to the hit effect prefab.", this);
            Destroy(gameObject);
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < animationClip.length)
        {
            animationClip.SampleAnimation(gameObject, elapsed);
            elapsed += Time.deltaTime;
            yield return null;
        }

        animationClip.SampleAnimation(gameObject, animationClip.length);
        Destroy(gameObject);
    }
}
