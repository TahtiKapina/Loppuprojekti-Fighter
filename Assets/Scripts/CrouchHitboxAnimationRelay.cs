using UnityEngine;

public class CrouchHitboxAnimationRelay : MonoBehaviour
{
    [SerializeField] private Collider2D playerCollider;
    [SerializeField] private float hitboxOffsetY;
    [SerializeField, Min(0f)] private float topShrink;

    private BoxCollider2D boxCollider;
    private CapsuleCollider2D capsuleCollider;
    private Vector2 standingOffset;
    private Vector2 standingSize;

    private void Awake()
    {
        if (playerCollider == null)
            playerCollider = GetComponentInParent<Collider2D>();

        if (playerCollider is BoxCollider2D box)
        {
            boxCollider = box;
            standingSize = box.size;
        }
        else if (playerCollider is CapsuleCollider2D capsule)
        {
            capsuleCollider = capsule;
            standingSize = capsule.size;
        }
        else
        {
            Debug.LogError(
                "Assign a BoxCollider2D or CapsuleCollider2D to the crouch hitbox relay.",
                this);
            enabled = false;
            return;
        }

        standingOffset = playerCollider.offset;
    }

    private void LateUpdate()
    {
        float minimumHeight = capsuleCollider != null &&
                              capsuleCollider.direction == CapsuleDirection2D.Vertical
            ? standingSize.x
            : 0.01f;

        float height = Mathf.Max(minimumHeight, standingSize.y - topShrink);
        float appliedShrink = standingSize.y - height;

        Vector2 size = new Vector2(standingSize.x, height);

        if (boxCollider != null)
            boxCollider.size = size;
        else
            capsuleCollider.size = size;

        // Move the center down by half the shrink so the collider's top stays put.
        playerCollider.offset = standingOffset +
            new Vector2(0f, hitboxOffsetY - appliedShrink * 0.5f);
    }
}