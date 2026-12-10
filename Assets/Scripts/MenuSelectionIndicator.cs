using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class MenuSelectionIndicator : MonoBehaviour
{
    [Header("Indicator Setup")]
    [SerializeField] private RawImage indicatorImage;
    [SerializeField] private Vector2 offset = new Vector2(-120f, 0f); // Left of button by default
    [SerializeField] private float moveSpeed = 20f; // 0 = instant snap
    [SerializeField] private bool hideWhenNothingSelected = true;

    private RectTransform indicatorRect;
    private Canvas parentCanvas;
    private GameObject lastSelected;

    private void Awake()
    {
        if (indicatorImage == null)
            indicatorImage = GetComponent<RawImage>();

        if (indicatorImage != null)
        {
            indicatorRect = indicatorImage.rectTransform;
            parentCanvas = indicatorRect.GetComponentInParent<Canvas>();
        }
    }

    private void Update()
    {
        if (indicatorRect == null || EventSystem.current == null)
            return;

        GameObject current = EventSystem.current.currentSelectedGameObject;

        bool isValidSelection = current != null && current.activeInHierarchy && (parentCanvas == null || current.transform.IsChildOf(parentCanvas.transform)) && current.GetComponent<Selectable>() != null;

        if (!isValidSelection)
        {
            if (hideWhenNothingSelected && indicatorImage.gameObject.activeSelf)
                indicatorImage.gameObject.SetActive(false);

            lastSelected = null;
            return;
        }

        if (!indicatorImage.gameObject.activeSelf)
            indicatorImage.gameObject.SetActive(true);

        RectTransform targetRect = current.GetComponent<RectTransform>();
        if (targetRect == null)
            return;

        if (!indicatorImage.gameObject.activeSelf)
            indicatorImage.gameObject.SetActive(true);

        Vector3 worldCenter = targetRect.TransformPoint(targetRect.rect.center);
        Vector3 desiredWorldPos = worldCenter + (Vector3)offset;

        if (moveSpeed <= 0f)
        {
            indicatorRect.position = desiredWorldPos;
        }
        else
        {
            float t = 1f - Mathf.Exp(-moveSpeed * Time.unscaledDeltaTime);
            indicatorRect.position = Vector3.Lerp(indicatorRect.position, desiredWorldPos, t);
        }

        lastSelected = current;
    }

    public static class UISelectionHelper
    {
        public static void SelectFirstButton(GameObject targetButton)
        {
            if (EventSystem.current == null || targetButton == null) return;

            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(targetButton);
        }
    }
}
