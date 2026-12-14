using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class MenuSelectionIndicator : MonoBehaviour
{
    [Header("Indicator Setup")]
    [SerializeField] private RawImage indicatorImage;
    [SerializeField] private Vector2 offset = new Vector2(-120f, 0f);
    [SerializeField] private float moveSpeed = 20f;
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

        if (!IsValidSelection(current) && HasNavigationInput())
        {
            GameObject target = IsValidSelection(lastSelected)
                ? lastSelected
                : FindFirstSelectable();

            if (target != null)
            {
                EventSystem.current.SetSelectedGameObject(target);
                current = target;
            }
        }

        if (!IsValidSelection(current))
        {
            if (hideWhenNothingSelected && indicatorImage.gameObject.activeSelf)
                indicatorImage.gameObject.SetActive(false);

            return;
        }

        if (!indicatorImage.gameObject.activeSelf)
            indicatorImage.gameObject.SetActive(true);

        RectTransform targetRect = current.GetComponent<RectTransform>();
        if (targetRect == null)
            return;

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

    private bool IsValidSelection(GameObject candidate)
    {
        if (candidate == null || !candidate.activeInHierarchy)
            return false;

        if (parentCanvas != null && !candidate.transform.IsChildOf(parentCanvas.transform))
            return false;

        Selectable selectable = candidate.GetComponent<Selectable>();
        return selectable != null && selectable.IsInteractable();
    }

    private GameObject FindFirstSelectable()
    {
        if (parentCanvas == null)
            return null;

        Selectable[] selectables = parentCanvas.GetComponentsInChildren<Selectable>();
        foreach (Selectable selectable in selectables)
        {
            if (selectable != null && IsValidSelection(selectable.gameObject))
                return selectable.gameObject;
        }

        return null;
    }

    private bool HasNavigationInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null &&
            (keyboard.wKey.wasPressedThisFrame ||
             keyboard.aKey.wasPressedThisFrame ||
             keyboard.sKey.wasPressedThisFrame ||
             keyboard.dKey.wasPressedThisFrame ||
             keyboard.upArrowKey.wasPressedThisFrame ||
             keyboard.downArrowKey.wasPressedThisFrame ||
             keyboard.leftArrowKey.wasPressedThisFrame ||
             keyboard.rightArrowKey.wasPressedThisFrame))
        {
            return true;
        }

        foreach (Gamepad gamepad in Gamepad.all)
        {
            if (gamepad.dpad.up.wasPressedThisFrame ||
                gamepad.dpad.down.wasPressedThisFrame ||
                gamepad.dpad.left.wasPressedThisFrame ||
                gamepad.dpad.right.wasPressedThisFrame ||
                gamepad.leftStick.ReadValue().sqrMagnitude >= 0.25f)
            {
                return true;
            }
        }

        return false;
    }

    public static class UISelectionHelper
    {
        public static void SelectFirstButton(GameObject targetButton)
        {
            if (EventSystem.current == null || targetButton == null)
                return;

            EventSystem.current.SetSelectedGameObject(null);
            EventSystem.current.SetSelectedGameObject(targetButton);
        }
    }
}
