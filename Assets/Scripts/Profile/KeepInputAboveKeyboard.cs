using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;

// Attach to the existing profile name input. The complete form scrolls as one unit.
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_InputField))]
[DefaultExecutionOrder(100)]
public sealed class KeepInputAboveKeyboard : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    [SerializeField, Min(0f)] private float paddingPixels = 16f;
    [SerializeField, Min(0.05f)] private float smoothTime = 0.2f;
    [SerializeField, Min(0.3f)] private float longPressSeconds = 0.55f;

    private TMP_InputField input;
    private RectTransform field;
    private RectTransform modal;
    private RectTransform viewport;
    private RectTransform content;
    private Canvas rootCanvas;
    private Canvas fieldCanvas;
    private bool originalOverrideSorting;
    private ProfileFormKeyboardScrollRect scroll;
    private readonly Vector3[] corners = new Vector3[4];
    private float viewportVelocity;
    private float scrollVelocity;
    private float previousKeyboardTop = -1f;
    private bool automaticScroll;
    private int pendingCaret = -1;
    private bool holding;
    private int heldPointer;
    private float holdStarted;
    private Vector2 holdPosition;
    private RectTransform pasteMenu;

    private void Awake()
    {
        input = GetComponent<TMP_InputField>();
        field = (RectTransform)transform;
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null)
            rootCanvas = canvas.rootCanvas;
        fieldCanvas = GetComponent<Canvas>();
        if (fieldCanvas != null)
            originalOverrideSorting = fieldCanvas.overrideSorting;

        input.customCaretColor = true;
        input.caretColor = new Color(0.18f, 0.08f, 0.02f, 1f);
        input.caretWidth = 3;
        input.onFocusSelectAll = false;
        input.richText = false;
        input.shouldHideSoftKeyboard = false;
        input.shouldHideMobileInput = true;
        input.onValueChanged.AddListener(DismissPasteMenu);
        input.onDeselect.AddListener(DismissPasteMenu);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        HidePasteMenu();
        if (eventData.button == PointerEventData.InputButton.Left &&
            input.IsInteractable() && !input.readOnly)
        {
            holding = true;
            heldPointer = eventData.pointerId;
            holdStarted = Time.unscaledTime;
            holdPosition = eventData.position;
        }
        QueueRtlCaret(eventData);
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (eventData.pointerId == heldPointer)
            holding = false;
    }

    public void OnDrag(PointerEventData eventData)
    {
        float threshold = EventSystem.current != null
            ? Mathf.Max(12f, EventSystem.current.pixelDragThreshold) : 12f;
        if (eventData.pointerId == heldPointer &&
            (eventData.position - holdPosition).sqrMagnitude > threshold * threshold)
        {
            holding = false;
            HidePasteMenu();
        }
        // On this single-line name field, dragging moves the RTL caret.
        QueueRtlCaret(eventData);
    }

    private void UpdateLongPress()
    {
        if (!input.isFocused || input.readOnly || !input.IsInteractable())
        {
            holding = false;
            HidePasteMenu();
            return;
        }
        if (holding && Time.unscaledTime - holdStarted >= longPressSeconds)
        {
            holding = false;
            ShowPasteMenu();
        }
    }

    private void ShowPasteMenu()
    {
        if (pasteMenu == null)
        {
            var menu = new GameObject("LongPressPaste", typeof(RectTransform), typeof(Image));
            pasteMenu = (RectTransform)menu.transform;
            pasteMenu.SetParent(field, false);
            pasteMenu.anchorMin = pasteMenu.anchorMax = new Vector2(0.5f, 1f);
            pasteMenu.pivot = new Vector2(0.5f, 0f);
            pasteMenu.sizeDelta = new Vector2(180f, 74f);
            menu.GetComponent<Image>().color = new Color(0.98f, 0.89f, 0.72f);
            menu.GetComponent<Image>().maskable = false;
            // Keep the popup above the title and outside ancestor clipping,
            // while retaining the input as its parent so keyboard focus is kept.
            var menuCanvas = menu.AddComponent<Canvas>();
            menuCanvas.overrideSorting = true;
            menuCanvas.sortingLayerID = rootCanvas.sortingLayerID;
            menuCanvas.sortingOrder = Mathf.Max(rootCanvas.sortingOrder,
                fieldCanvas != null ? fieldCanvas.sortingOrder : 0) + 20;
            menu.AddComponent<GraphicRaycaster>();
            menu.AddComponent<ProfileNamePasteMenu>().owner = this;

            var labelObject = new GameObject("Label", typeof(RectTransform));
            var labelRect = (RectTransform)labelObject.transform;
            labelRect.SetParent(pasteMenu, false);
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
            var label = labelObject.AddComponent<TextMeshProUGUI>();
            label.font = input.textComponent.font;
            label.text = "Paste";
            label.fontSize = 32f;
            label.alignment = TextAlignmentOptions.Center;
            label.color = input.caretColor;
            label.raycastTarget = false;
            label.maskable = false;
        }
        pasteMenu.gameObject.SetActive(true);
        pasteMenu.SetAsLastSibling();
        PositionPasteMenuAtCaret();
    }

    private void PositionPasteMenuAtCaret()
    {
        if (pasteMenu == null || !pasteMenu.gameObject.activeSelf)
            return;

        TMP_Text text = input.textComponent;
        TMP_TextInfo info = text.textInfo;
        if (info.characterCount == 0)
        {
            pasteMenu.pivot = new Vector2(0.5f, 0f);
            pasteMenu.anchoredPosition = new Vector2(0f, 8f);
            return;
        }

        // Match the position TMP uses to draw the visible insertion caret.
        int index = Mathf.Clamp(input.caretPosition, 0, info.characterCount - 1);
        TMP_CharacterInfo character = info.characterInfo[index == 0 ? 0 : index - 1];
        float x = index == 0 ? character.origin : character.xAdvance;
        pasteMenu.pivot = new Vector2(0.5f, 0f);
        pasteMenu.position = text.rectTransform.TransformPoint(
            new Vector3(x, character.ascender + 10f, 0f));

        if (viewport != null)
        {
            Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, pasteMenu);
            Rect area = viewport.rect;
            if (bounds.max.y > area.yMax - 4f)
            {
                pasteMenu.pivot = new Vector2(0.5f, 1f);
                pasteMenu.position = text.rectTransform.TransformPoint(
                    new Vector3(x, character.descender - 10f, 0f));
                bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, pasteMenu);
            }
            float shiftX = Mathf.Max(0f, area.xMin + 4f - bounds.min.x)
                + Mathf.Min(0f, area.xMax - 4f - bounds.max.x);
            float shiftY = Mathf.Max(0f, area.yMin + 4f - bounds.min.y)
                + Mathf.Min(0f, area.yMax - 4f - bounds.max.y);
            pasteMenu.position += viewport.TransformVector(new Vector3(shiftX, shiftY, 0f));
        }
    }

    private void HidePasteMenu()
    {
        if (pasteMenu != null)
            pasteMenu.gameObject.SetActive(false);
    }

    private void DismissPasteMenu(string value)
    {
        HidePasteMenu();
    }

    public void PasteFromMenu()
    {
        if (!input.isFocused || input.readOnly || !input.IsInteractable())
            return;
        // Clipboard access happens only after the user explicitly taps Paste.
        string clipboard = GUIUtility.systemCopyBuffer;
        HidePasteMenu();
        if (string.IsNullOrEmpty(clipboard))
            return;
        clipboard = clipboard.Replace("\r\n", " ").Replace("\r", " ").Replace("\n", " ");
        string text = input.text;
        int start = Mathf.Clamp(Mathf.Min(input.selectionStringAnchorPosition,
            input.selectionStringFocusPosition), 0, text.Length);
        int end = Mathf.Clamp(Mathf.Max(input.selectionStringAnchorPosition,
            input.selectionStringFocusPosition), start, text.Length);
        if (input.characterLimit > 0)
        {
            int available = Mathf.Max(0, input.characterLimit - text.Length + end - start);
            if (clipboard.Length > available)
            {
                if (available > 0 && char.IsHighSurrogate(clipboard[available - 1]))
                    available--;
                clipboard = clipboard.Substring(0, available);
            }
        }
        if (clipboard.Length == 0)
            return;
        input.text = text.Substring(0, start) + clipboard + text.Substring(end);
        input.stringPosition = Mathf.Min(start + clipboard.Length, input.text.Length);
        var keyboard = input.touchScreenKeyboard;
        if (keyboard != null)
        {
            keyboard.text = input.text;
            if (keyboard.canSetSelection)
                keyboard.selection = new RangeInt(input.stringPosition, 0);
        }
        input.ForceLabelUpdate();
    }

    private void QueueRtlCaret(PointerEventData eventData)
    {
        TMP_Text text = input.textComponent;
        if (eventData.button != PointerEventData.InputButton.Left ||
            !input.IsInteractable() || input.readOnly || text == null ||
            !text.isRightToLeftText || input.text.Length == 0)
            return;

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            text.rectTransform, eventData.position, eventData.pressEventCamera, out Vector2 point))
            return;

        TMP_TextInfo info = text.textInfo;
        float nearestDistance = float.PositiveInfinity;
        int first = -1;
        int last = -1;
        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo character = info.characterInfo[i];
            // TMP appends an invisible caret marker beyond the editable string.
            if (character.index >= input.text.Length || character.character == '\u200B' ||
                character.character == '\uFFFF' || character.character == '\u0003')
                continue;
            if (first < 0)
                first = i;
            last = i;
            ConsiderCaretBoundary(point.x, character.origin, character.index, ref nearestDistance);
            ConsiderCaretBoundary(point.x, character.xAdvance,
                character.index + character.stringLength, ref nearestDistance);
        }

        // Include both logical endpoints explicitly, even with shaping placeholders.
        if (first >= 0)
        {
            ConsiderCaretBoundary(point.x, info.characterInfo[first].origin, 0, ref nearestDistance);
            ConsiderCaretBoundary(point.x, info.characterInfo[last].xAdvance,
                input.text.Length, ref nearestDistance);
        }
    }

    private void ConsiderCaretBoundary(float pointerX, float boundaryX, int position, ref float nearestDistance)
    {
        float distance = Mathf.Abs(pointerX - boundaryX);
        if (distance <= nearestDistance)
        {
            nearestDistance = distance;
            pendingCaret = Mathf.Clamp(position, 0, input.text.Length);
        }
    }

    private void ApplyPendingCaret()
    {
        if (pendingCaret < 0)
            return;
        int position = pendingCaret;
        pendingCaret = -1;
        if (!input.isFocused)
            return;
        // Run after TMP's own pointer processing and keyboard update.
        input.stringPosition = Mathf.Min(position, input.text.Length);
        TouchScreenKeyboard keyboard = input.touchScreenKeyboard;
        if (keyboard != null && keyboard.canSetSelection)
            keyboard.selection = new RangeInt(input.stringPosition, 0);
        input.ForceLabelUpdate();
    }


    private bool EnsureScrollView()
    {
        if (viewport != null)
            return true;
        if (rootCanvas == null)
            return false;
        Transform parent = field.parent;
        while (parent != null && parent.name != "CreateProfileModal")
            parent = parent.parent;
        modal = parent as RectTransform;
        if (modal == null || modal.rect.height <= 0f)
            return false;

        var formParts = new List<RectTransform>();
        foreach (Transform child in modal)
        {
            if (child.name != "DimOverlay" && child is RectTransform rect)
                formParts.Add(rect);
        }

        var viewObject = new GameObject("KeyboardScrollViewport",
            typeof(RectTransform), typeof(RectMask2D));
        viewport = (RectTransform)viewObject.transform;
        viewport.SetParent(modal, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = viewport.offsetMax = Vector2.zero;

        var contentObject = new GameObject("FormContent", typeof(RectTransform));
        content = (RectTransform)contentObject.transform;
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0f, modal.rect.height);
        content.anchoredPosition = Vector2.zero;

        foreach (RectTransform part in formParts)
        {
            Vector2 position = part.anchoredPosition;
            Vector2 size = part.sizeDelta;
            Vector3 scale = part.localScale;
            Quaternion rotation = part.localRotation;
            part.SetParent(content, false);
            part.anchoredPosition = position;
            part.sizeDelta = size;
            part.localScale = scale;
            part.localRotation = rotation;
        }

        scroll = viewObject.AddComponent<ProfileFormKeyboardScrollRect>();
        scroll.owner = this;
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;
        scroll.decelerationRate = 0.1f;
        scroll.enabled = false;
        return true;
    }

    public void StopAutomaticScroll()
    {
        holding = false;
        HidePasteMenu();
        automaticScroll = false;
        scrollVelocity = 0f;
    }

    private void LateUpdate()
    {
        ApplyPendingCaret();
        UpdateLongPress();
        if (Application.platform == RuntimePlatform.IPhonePlayer)
        {
            PositionPasteMenuAtCaret();
            return;
        }

        if (!Application.isMobilePlatform || rootCanvas == null)
            return;

        bool editing = input.isFocused && TouchScreenKeyboard.visible;
        float keyboardTop = editing ? GetKeyboardTop() : 0f;
        if (viewport == null && (keyboardTop <= 0f || !EnsureScrollView()))
            return;

        // Existing board, title, avatar choices and buttons all remain visible.
        // Restore the full original layout as the keyboard closes.
        content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, modal.rect.height);
        Camera uiCamera = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : rootCanvas.worldCamera;
        Vector2 screenOrigin = RectTransformUtility.WorldToScreenPoint(uiCamera, modal.position);
        Vector2 screenUp = RectTransformUtility.WorldToScreenPoint(uiCamera,
            modal.TransformPoint(Vector3.up));
        float pixelsPerUnit = Mathf.Max(0.001f, Mathf.Abs(screenUp.y - screenOrigin.y));
        float targetInset = Mathf.Clamp(keyboardTop / pixelsPerUnit, 0f, modal.rect.height);

        if (Mathf.Abs(previousKeyboardTop - keyboardTop) > 4f)
        {
            previousKeyboardTop = keyboardTop;
            automaticScroll = true;
            scroll.StopMovement();
        }
        scroll.enabled = keyboardTop > 0f;
        if (fieldCanvas != null)
            fieldCanvas.overrideSorting = keyboardTop > 0f ? false : originalOverrideSorting;

        float inset = Mathf.SmoothDamp(viewport.offsetMin.y, targetInset,
            ref viewportVelocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
        if (Mathf.Abs(inset - targetInset) < 0.1f)
            inset = targetInset;
        viewport.offsetMin = new Vector2(0f, inset);

        if (automaticScroll || keyboardTop <= 0f)
        {
            float targetOffset = 0f;
            if (keyboardTop > 0f)
            {
                field.GetWorldCorners(corners);
                float bottom = RectTransformUtility.WorldToScreenPoint(uiCamera, corners[0]).y;
                float originalBottom = bottom - content.anchoredPosition.y * pixelsPerUnit;
                targetOffset = Mathf.Max(0f, (keyboardTop + paddingPixels - originalBottom) / pixelsPerUnit);
                targetOffset = Mathf.Min(targetOffset, Mathf.Max(0f, content.rect.height - viewport.rect.height));
            }
            float offset = Mathf.SmoothDamp(content.anchoredPosition.y, targetOffset,
                ref scrollVelocity, smoothTime, Mathf.Infinity, Time.unscaledDeltaTime);
            if (Mathf.Abs(offset - targetOffset) < 0.1f)
                offset = targetOffset;
            content.anchoredPosition = new Vector2(0f, offset);
            scroll.StopMovement();
        }
        PositionPasteMenuAtCaret();
    }

    private static float GetKeyboardTop()
    {
        Rect keyboardArea = TouchScreenKeyboard.area;
        if (keyboardArea.height > 0f)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // Unity 6000.6 reports Android keyboard coordinates from the top left.
            return Screen.height - keyboardArea.y;
#else
            return keyboardArea.yMax;
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        // Unity reports no area on Android versions below API 30.
        try
        {
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var window = activity.Call<AndroidJavaObject>("getWindow"))
            using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
            using (var frame = new AndroidJavaObject("android.graphics.Rect"))
            {
                decor.Call("getWindowVisibleDisplayFrame", frame);
                int height = decor.Call<int>("getHeight");
                int hiddenHeight = height - frame.Get<int>("bottom");
                // Ignore navigation bars and a window already resized above the IME.
                if (height > 0 && hiddenHeight > height * 0.15f)
                    return hiddenHeight * (float)Screen.height / height;
            }
        }
        catch (AndroidJavaException)
        {
            // Leave the form in its original position if the native view is unavailable.
        }
#endif
        return 0f;
    }


    private void OnDisable()
    {
        holding = false;
        HidePasteMenu();
        pendingCaret = -1;
        previousKeyboardTop = -1f;
        viewportVelocity = scrollVelocity = 0f;
        automaticScroll = false;
        if (content != null)
            content.anchoredPosition = Vector2.zero;
        if (viewport != null)
            viewport.offsetMin = Vector2.zero;
        if (scroll != null)
        {
            scroll.StopMovement();
            scroll.enabled = false;
        }
        if (fieldCanvas != null)
            fieldCanvas.overrideSorting = originalOverrideSorting;
    }

    private void OnDestroy()
    {
        if (input != null)
        {
            input.onValueChanged.RemoveListener(DismissPasteMenu);
            input.onDeselect.RemoveListener(DismissPasteMenu);
        }
    }
}

// Pointer-only menu retains the name field's keyboard focus and selection.
public sealed class ProfileNamePasteMenu : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public KeepInputAboveKeyboard owner;
    public void OnPointerDown(PointerEventData eventData) { }
    public void OnPointerUp(PointerEventData eventData) { }
    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left && owner != null)
            owner.PasteFromMenu();
    }
}

// Drag the board outside the input to scroll; dragging inside edits the name.
public sealed class ProfileFormKeyboardScrollRect : ScrollRect
{
    public KeepInputAboveKeyboard owner;

    public override void OnBeginDrag(PointerEventData eventData)
    {
        if (owner != null)
            owner.StopAutomaticScroll();
        base.OnBeginDrag(eventData);
    }
}
