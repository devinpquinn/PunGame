using System.Collections;
using System.Collections.Generic;
using System.Text;
using Febucci.TextAnimatorForUnity.TextMeshPro;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class GameController : MonoBehaviour
{
    const string HideOpenTag = "<color=#FFFFFF00>";
    const string HideCloseTag = "</color>";

    [SerializeField, TextArea] string sentence = "The quick brown fox jumps over the lazy dog.";
    [SerializeField] TMP_Text sentenceText;
    [SerializeField] TMP_Text deemphasizedText;
    [SerializeField] TMP_Text selectedText;
    [Tooltip("RectTransform whose width is set to the sentence's preferred width when the text is applied.")]
    [SerializeField] RectTransform sentenceWidthTarget;
    [Tooltip("Optional visual for the selection box (e.g. a semi-transparent Image).")]
    [SerializeField] RectTransform selectionBox;
    [Tooltip("Canvas Group on the selection box, faded out when a selection is released. If unset, it is looked up on the selection box.")]
    [SerializeField] CanvasGroup selectionBoxCanvasGroup;
    [Tooltip("Seconds the selection box takes to fade out after the mouse is released. The player cannot start a new selection until the fade completes.")]
    [SerializeField] float selectionBoxFadeDuration = 0.2f;
    [Tooltip("While dragging, the selection box is hidden (via its Canvas Group) if its width or height is below this size, in the selection box parent's local units.")]
    [SerializeField] float minSelectionBoxDimension = 10f;
    [Tooltip("Seconds the full sentence takes to crossfade into the deemphasized/selected text when a selection begins. Set to 0 to switch instantly.")]
    [SerializeField] float selectionCrossfadeDuration = 0.15f;
    [Tooltip("Pixels the mouse must move while held before selection starts.")]
    [SerializeField] float dragThreshold = 8f;
    [Tooltip("Color of the selected text while a correct selection's audio plays.")]
    [SerializeField] Color correctSelectionColor = Color.green;
    [Tooltip("Sound played as soon as the mouse is released on a correct selection.")]
    [SerializeField] AudioClip correctSelectionClip;
    [Tooltip("Volume of the correct selection sound.")]
    [SerializeField, Range(0f, 1f)] float correctSelectionVolume = 0.5f;

    [Tooltip("Text Animator on the selected text, used to play an effect on a correct selection. If left unset, it is looked up on the selected text object.")]
    [SerializeField] TextAnimator_TMP selectedTextAnimator;
    [Tooltip("Text Animator effect tag whose one-shot appearance plays on each character as it is selected. Should be an effect with an appearance (e.g. bounce).")]
    [SerializeField] string selectionEffectTag = "bounce";
    [Tooltip("Text Animator effect tag applied to a correct selection while its audio plays.")]
    [SerializeField] string correctSelectionEffectTag = "wave";
    [Tooltip("Seconds the correct-selection effect takes to ease out (characters settle back to rest) once the answer audio finishes. Set to 0 to stop it instantly.")]
    [SerializeField, Min(0f)] float correctSelectionEaseOutDuration = 0.35f;
    [Tooltip("Text Animator appearance effect tag used to animate the remaining (non-selected) characters back in after a correct selection's audio finishes. Should be an effect with an appearance (e.g. fade).")]
    [SerializeField] string revealBackEffectTag = "fade";
    [Tooltip("Delay between each step as the remaining text spreads outward from the selection. Set to 0 to reveal it all at once.")]
    [SerializeField] float revealBackPerCharDelay = 0.03f;
    [Tooltip("Short sounds played on each step as the remaining text spreads outward from the selection. One is chosen at random per step (never the same clip twice in a row), and its pitch rises with each step. Leave empty for no sound.")]
    [SerializeField] List<AudioClip> revealStepClips = new List<AudioClip>();
    [Tooltip("Volume of each reveal step sound.")]
    [SerializeField, Range(0f, 1f)] float revealStepVolume = 0.5f;
    [Tooltip("Pitch of the first reveal step, in semitones relative to the clip's original pitch.")]
    [SerializeField] float revealStepStartSemitones = 0f;
    [Tooltip("Total pitch rise, in semitones, from the first reveal step to the last (12 = one octave).")]
    [SerializeField] float revealStepRiseSemitones = 12f;
    [Tooltip("Snap each step's pitch to a major pentatonic scale for a melodic arpeggio. When off, the pitch glides smoothly.")]
    [SerializeField] bool revealStepQuantizeToScale = true;

    [Tooltip("Sounds played when the selection box selects a character. One is chosen at random each time (never the same clip twice in a row). Leave empty for no sound.")]
    [SerializeField] List<AudioClip> charSelectClips = new List<AudioClip>();
    [Tooltip("Volume of the character select sound.")]
    [SerializeField, Range(0f, 1f)] float charSelectVolume = 0.5f;
    [Tooltip("Random pitch variation of the character select sound, in semitones up or down from the clip's original pitch.")]
    [SerializeField, Min(0f)] float charSelectPitchVariationSemitones = 1f;

    [SerializeField] Button playButton;
    [SerializeField] GameObject buttonImage;
    [SerializeField] GameObject buttonImagePressed;
    [SerializeField] AudioSource sentenceAudioSource;
    [SerializeField] AudioClip sentenceClip;
    [Tooltip("Sound played when the play button is pressed in.")]
    [SerializeField] AudioClip playButtonPressClip;
    [Tooltip("Sound played when the play button pops back out after the sentence audio finishes.")]
    [SerializeField] AudioClip playButtonReleaseClip;
    [Tooltip("Volume of the play button press and release sounds.")]
    [SerializeField, Range(0f, 1f)] float playButtonSoundVolume = 0.5f;

    [Header("Cursor")]
    [Tooltip("UI Image drawn on the canvas in place of the OS cursor, so it is affected by post-processing. It is kept as the last sibling so it draws on top. Leave unset to use the OS cursor.")]
    [SerializeField] Image cursorImage;
    [Tooltip("Sprite shown on the cursor image normally.")]
    [SerializeField] Sprite defaultCursorSprite;
    [Tooltip("Sprite shown on the cursor image while the left mouse button is held (clicking and dragging). Falls back to the default sprite if unset.")]
    [SerializeField] Sprite dragCursorSprite;
    [Tooltip("Pixel within the cursor sprites that acts as the click point, measured from the sprite's top-left.")]
    [SerializeField] Vector2 cursorHotspot = new Vector2(3f, 2f);

    [Header("Puzzle")]
    [Tooltip("The puzzle to load. When set, overrides the sentence/clip above.")]
    [SerializeField] PuzzleData puzzle;

    [Header("Clues & Answers")]
    [Tooltip("Parent the spawned clue objects are added under.")]
    [SerializeField] Transform clueParent;
    [Tooltip("Parent the spawned answer objects are added under.")]
    [SerializeField] Transform answerParent;
    [Tooltip("Prefab spawned for each clue. Must contain a TMP_Text.")]
    [SerializeField] GameObject cluePrefab;
    [Tooltip("Prefab spawned for each answer. Must contain a TMP_Text.")]
    [SerializeField] GameObject answerPrefab;
    [Tooltip("Text Animator disappearance effect tag played on each clue character as a solved clue transitions out (e.g. fade). Uses a Text Animator on the clue's foreground text, added at runtime if missing.")]
    [SerializeField] string clueOutEffectTag = "fade";
    [Tooltip("Text Animator appearance effect tag played on each answer character as a solved answer transitions in (e.g. fade). Uses a Text Animator on the answer's foreground text, added at runtime if missing.")]
    [SerializeField] string answerInEffectTag = "fade";
    [Tooltip("Delay between each character as a solved clue transitions out and its answer transitions in. Set to 0 to transition all characters at once.")]
    [SerializeField] float clueTransitionPerCharDelay = 0.03f;
    [Tooltip("Short sounds played for each character as a solved clue transitions out and its answer transitions in. One is chosen at random per character (never the same clip twice in a row). The pitch falls as the clue animates out and rises as the answer animates in. Leave empty for no sound.")]
    [SerializeField] List<AudioClip> clueTransitionClips = new List<AudioClip>();
    [Tooltip("Volume of each clue transition sound.")]
    [SerializeField, Range(0f, 1f)] float clueTransitionVolume = 0.5f;
    [Tooltip("Pitch of the first clue-out sound, in semitones relative to the clip's original pitch.")]
    [SerializeField] float clueOutStartSemitones = 0f;
    [Tooltip("Total pitch fall, in semitones, from the first to the last clue character as it animates out (12 = one octave).")]
    [SerializeField] float clueOutFallSemitones = 12f;
    [Tooltip("Pitch of the first answer-in sound, in semitones relative to the clip's original pitch.")]
    [SerializeField] float answerInStartSemitones = -12f;
    [Tooltip("Total pitch rise, in semitones, from the first to the last answer character as it animates in (12 = one octave).")]
    [SerializeField] float answerInRiseSemitones = 12f;
    [Tooltip("Snap each clue transition sound's pitch to a major pentatonic scale for a melodic arpeggio. When off, the pitch glides smoothly.")]
    [SerializeField] bool clueTransitionQuantizeToScale = true;
    [Tooltip("Seconds a solved answer takes to fade from the correct selection color back to its base color after it has fully animated in.")]
    [SerializeField, Min(0f)] float answerHighlightFadeDuration = 0.3f;

    Camera uiCamera;
    Color selectedTextDefaultColor;
    Vector3[] charCenters;
    int[] charSourceIndices;
    bool[] charSelected;
    bool[] sourceSelected;
    Vector2 dragStart;
    bool isPressPending;
    bool isSelecting;
    bool wasAudioPlaying;
    bool playButtonReleaseSoundPending;
    bool isResolving;
    bool isFadingSelectionBox;

    CanvasGroup sentenceTextCanvasGroup;
    CanvasGroup deemphasizedTextCanvasGroup;
    CanvasGroup selectedTextCanvasGroup;

    readonly List<ClueRuntime> clueRuntimes = new List<ClueRuntime>();
    int pendingSolveIndex = -1;

    bool IsAudioPlaying => sentenceAudioSource != null && sentenceAudioSource.isPlaying;

    class ClueRuntime
    {
        public ClueEntry data;
        public TMP_Text clueBackground;
        public TMP_Text clueForeground;
        public TMP_Text answerBackground;
        public TMP_Text answerForeground;
        public Color answerForegroundBaseColor;
        public bool solved;
    }

    void Start()
    {
        if (puzzle != null)
        {
            sentence = puzzle.sentence;
            sentenceClip = puzzle.sentenceClip;
        }

        ApplySentenceText();
        selectedTextDefaultColor = selectedText.color;

        if (selectedTextAnimator == null && selectedText != null)
            selectedTextAnimator = selectedText.GetComponent<TextAnimator_TMP>();
        // The animator is only enabled while a correct selection plays its effect.
        if (selectedTextAnimator != null) selectedTextAnimator.enabled = false;

        sentenceTextCanvasGroup = GetOrAddCanvasGroup(sentenceText);
        deemphasizedTextCanvasGroup = GetOrAddCanvasGroup(deemphasizedText);
        selectedTextCanvasGroup = GetOrAddCanvasGroup(selectedText);

        Canvas canvas = sentenceText.canvas;
        uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        SetUpCursorImage();

        if (selectionBox != null)
        {
            selectionBox.anchorMin = selectionBox.anchorMax = selectionBox.pivot = new Vector2(0.5f, 0.5f);
            if (selectionBoxCanvasGroup == null)
                selectionBoxCanvasGroup = selectionBox.GetComponent<CanvasGroup>();
            selectionBox.gameObject.SetActive(false);
        }

        if (playButton != null) playButton.onClick.AddListener(PlaySentence);

        SpawnClues();
        SetSelecting(false);
    }

    void ApplySentenceText()
    {
        sentenceText.text = sentence;
        deemphasizedText.text = sentence;
        selectedText.text = sentence;

        sentenceText.ForceMeshUpdate();
        if (sentenceWidthTarget != null)
            SetRectWidth(sentenceWidthTarget, sentenceText.preferredWidth);
    }

    static void SetRectWidth(RectTransform rt, float width)
    {
        rt.sizeDelta = new Vector2(width, rt.sizeDelta.y);
    }

    void SpawnClues()
    {
        clueRuntimes.Clear();
        if (puzzle == null) return;

        foreach (ClueEntry entry in puzzle.clues)
        {
            var rt = new ClueRuntime { data = entry };

            if (cluePrefab != null && clueParent != null)
            {
                GameObject go = Instantiate(cluePrefab, clueParent);
                GetTexts(go, out rt.clueBackground, out rt.clueForeground);
                SetText(rt.clueBackground, rt.clueForeground, entry.clueText);
                // An unanswered clue is emphasized.
                SetEmphasis(rt.clueBackground, rt.clueForeground, emphasized: true);
            }

            if (answerPrefab != null && answerParent != null)
            {
                GameObject go = Instantiate(answerPrefab, answerParent);
                GetTexts(go, out rt.answerBackground, out rt.answerForeground);
                if (rt.answerForeground != null) rt.answerForegroundBaseColor = rt.answerForeground.color;
                SetText(rt.answerBackground, rt.answerForeground, Obfuscate(entry.answerText));
                // An unsolved answer is de-emphasized.
                SetEmphasis(rt.answerBackground, rt.answerForeground, emphasized: false);
            }

            clueRuntimes.Add(rt);
        }
    }

    // Cancels any in-progress selection, audio, or transition and returns every clue and
    // answer to its unsolved state.
    void RestartPuzzle()
    {
        StopAllCoroutines();

        if (sentenceAudioSource != null) sentenceAudioSource.Stop();
        wasAudioPlaying = false;
        playButtonReleaseSoundPending = false;
        pendingSolveIndex = -1;
        if (playButton != null) playButton.interactable = true;
        SetPlayButtonVisual(pressed: false);

        isPressPending = false;
        isResolving = false;
        isFadingSelectionBox = false;
        if (selectionBox != null)
        {
            if (selectionBoxCanvasGroup != null) selectionBoxCanvasGroup.alpha = 1f;
            selectionBox.gameObject.SetActive(false);
        }

        selectedText.color = selectedTextDefaultColor;
        SetSelecting(false);

        foreach (ClueRuntime rt in clueRuntimes)
        {
            rt.solved = false;
            ResetClueText(rt.clueBackground, rt.clueForeground, rt.data.clueText, emphasized: true);
            ResetClueText(rt.answerBackground, rt.answerForeground, Obfuscate(rt.data.answerText), emphasized: false);
            if (rt.answerForeground != null) rt.answerForeground.color = rt.answerForegroundBaseColor;
        }
    }

    static void ResetClueText(TMP_Text background, TMP_Text foreground, string text, bool emphasized)
    {
        text = text ?? string.Empty;
        TextAnimator_TMP animator = foreground != null ? foreground.GetComponent<TextAnimator_TMP>() : null;

        // A transition may have been interrupted mid HideForOneFrame.
        if (foreground != null) foreground.canvasRenderer.SetAlpha(1f);
        SetEmphasis(background, foreground, emphasized);

        if (animator == null)
        {
            SetText(background, foreground, text);
            return;
        }

        if (background != null) background.text = text;

        if (!emphasized)
        {
            // The foreground is hidden; the next transition re-enables and reloads the animator.
            animator.enabled = false;
            foreground.text = text;
            return;
        }

        // Once Text Animator has driven a TMP text it stops TMP from rendering on its own
        // (renderMode = DontRender), so a visible foreground must stay animated and have
        // every character made visible again (a disappearance may have hidden them).
        animator.enabled = true;
        animator.SetText(text, hideText: false);
        animator.FirstVisibleCharacter = 0;
        animator.MaxVisibleCharacters = text.Length;
        animator.SetVisibilityEntireText(true, canPlayEffects: false);
    }

    // The regular (root) object holds the background text; its child holds the foreground text.
    static void GetTexts(GameObject go, out TMP_Text background, out TMP_Text foreground)
    {
        background = go.GetComponent<TMP_Text>();
        foreground = null;
        foreach (TMP_Text t in go.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t != background)
            {
                foreground = t;
                break;
            }
        }
    }

    static void SetText(TMP_Text background, TMP_Text foreground, string text)
    {
        if (background != null) background.text = text;
        if (foreground != null) foreground.text = text;
    }

    // Emphasized shows the foreground text; de-emphasized shows the background text.
    // The component's enabled flag is toggled (not the GameObject) because the
    // foreground object is a child of the background object.
    static void SetEmphasis(TMP_Text background, TMP_Text foreground, bool emphasized)
    {
        if (background != null) background.enabled = !emphasized;
        if (foreground != null) foreground.enabled = emphasized;
    }

    static string Obfuscate(string answer)
    {
        if (string.IsNullOrEmpty(answer)) return string.Empty;

        var sb = new StringBuilder(answer.Length);
        foreach (char c in answer)
            sb.Append(char.IsWhiteSpace(c) ? c : '?');
        return sb.ToString();
    }

    void PlaySentence()
    {
        AudioClip clip = sentenceClip != null
            ? sentenceClip
            : (sentenceAudioSource != null ? sentenceAudioSource.clip : null);

        if (PlayClip(clip))
        {
            SoundManager.PlayClip(playButtonPressClip, playButtonSoundVolume);
            playButtonReleaseSoundPending = true;
        }
    }

    bool PlayClip(AudioClip clip)
    {
        if (sentenceAudioSource == null || clip == null) return false;

        sentenceAudioSource.clip = clip;
        sentenceAudioSource.Play();
        wasAudioPlaying = true;
        if (playButton != null) playButton.interactable = false;
        SetPlayButtonVisual(pressed: true);
        return true;
    }

    void SetPlayButtonVisual(bool pressed)
    {
        if (buttonImage != null) buttonImage.SetActive(!pressed);
        if (buttonImagePressed != null) buttonImagePressed.SetActive(pressed);
    }

    void SetUpCursorImage()
    {
        if (cursorImage == null) return;

        Cursor.visible = false;
        cursorImage.raycastTarget = false;
        cursorImage.transform.SetAsLastSibling();
        RectTransform rt = cursorImage.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
    }

    void OnEnable()
    {
        if (cursorImage != null) Cursor.visible = false;
    }

    void OnDisable()
    {
        Cursor.visible = true;
        if (cursorImage != null) cursorImage.enabled = false;
    }

    void UpdateCursor(Mouse mouse)
    {
        if (cursorImage == null) return;

        Vector2 mousePos = mouse != null ? mouse.position.ReadValue() : Vector2.zero;
        bool onScreen = mouse != null && Application.isFocused
            && mousePos.x >= 0f && mousePos.y >= 0f && mousePos.x <= Screen.width && mousePos.y <= Screen.height;
        cursorImage.enabled = onScreen;
        if (!onScreen) return;

        bool dragging = mouse.leftButton.isPressed;
        Sprite sprite = dragging && dragCursorSprite != null ? dragCursorSprite : defaultCursorSprite;
        if (sprite != null && cursorImage.sprite != sprite) cursorImage.sprite = sprite;

        RectTransform rt = cursorImage.rectTransform;
        if (cursorImage.sprite != null)
        {
            Rect r = cursorImage.sprite.rect;
            rt.pivot = new Vector2(cursorHotspot.x / r.width, 1f - cursorHotspot.y / r.height);
        }

        var parent = (RectTransform)rt.parent;
        Canvas canvas = cursorImage.canvas;
        Camera cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, mousePos, cam, out Vector2 local))
            rt.localPosition = new Vector3(local.x, local.y, 0f);
    }

    void Update()
    {
        UpdateCursor(Mouse.current);

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
        {
            RestartPuzzle();
            return;
        }

        if (wasAudioPlaying && !IsAudioPlaying)
        {
            wasAudioPlaying = false;
            if (playButton != null) playButton.interactable = true;
            SetPlayButtonVisual(pressed: false);
            if (playButtonReleaseSoundPending)
            {
                playButtonReleaseSoundPending = false;
                SoundManager.PlayClip(playButtonReleaseClip, playButtonSoundVolume);
            }

            if (pendingSolveIndex >= 0)
            {
                int index = pendingSolveIndex;
                pendingSolveIndex = -1;
                ResolveClue(index);
            }
        }

        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        if (isResolving || isFadingSelectionBox) return;

        Vector2 mousePos = mouse.position.ReadValue();

        if (mouse.leftButton.wasPressedThisFrame)
        {
            if (IsAudioPlaying) return;
            dragStart = mousePos;
            isPressPending = true;
        }
        else if (isPressPending)
        {
            if (!mouse.leftButton.isPressed)
                isPressPending = false;
            else if (Vector2.Distance(dragStart, mousePos) >= dragThreshold)
            {
                isPressPending = false;
                BeginSelection(mousePos);
            }
        }
        else if (isSelecting && mouse.leftButton.isPressed)
            UpdateSelection(mousePos);
        else if (isSelecting)
            EndSelection();
    }

    void BeginSelection(Vector2 screenPos)
    {
        sourceSelected = new bool[sentence.Length];
        SetSelecting(true);
        ShowSelectionBox();
        PrepareSelectedTextEffect();
        RebuildTexts();

        // Text has no tags yet, so character indices map directly to the sentence.
        deemphasizedText.ForceMeshUpdate();
        TMP_TextInfo info = deemphasizedText.textInfo;
        int count = info.characterCount;

        charCenters = new Vector3[count];
        charSourceIndices = new int[count];
        charSelected = new bool[count];

        for (int i = 0; i < count; i++)
        {
            TMP_CharacterInfo ci = info.characterInfo[i];
            charCenters[i] = (ci.bottomLeft + ci.topRight) * 0.5f;
            charSourceIndices[i] = ci.index;
        }

        UpdateSelection(screenPos);
    }

    // Loads the whole sentence into the selected-text animator wrapped in the one-shot
    // appearance effect ({tag}...{/}), with every character hidden. Characters are then
    // revealed one-by-one in UpdateSelection, which plays the appearance as each is selected.
    void PrepareSelectedTextEffect()
    {
        if (selectedTextAnimator == null) return;

        selectedTextAnimator.enabled = true;
        selectedTextAnimator.SetAppearancesActive(true);
        selectedTextAnimator.SetText(WrapAppearance(sentence, selectionEffectTag), hideText: true);

        // Keep the whole text within the visible range; the per-character visible flags
        // (toggled in UpdateSelection) decide what actually shows and play the appearance.
        selectedTextAnimator.FirstVisibleCharacter = 0;
        selectedTextAnimator.MaxVisibleCharacters = sentence.Length;
        for (int i = 0; i < sentence.Length; i++)
            selectedTextAnimator.SetVisibilityChar(i, false, canPlayEffects: false);
    }

    void UpdateSelection(Vector2 screenPos)
    {
        Rect rect = Rect.MinMaxRect(
            Mathf.Min(dragStart.x, screenPos.x), Mathf.Min(dragStart.y, screenPos.y),
            Mathf.Max(dragStart.x, screenPos.x), Mathf.Max(dragStart.y, screenPos.y));

        bool changed = false;
        bool selectedAny = false;
        Transform textTransform = deemphasizedText.transform;

        for (int i = 0; i < charCenters.Length; i++)
        {
            Vector2 screenCenter = RectTransformUtility.WorldToScreenPoint(uiCamera, textTransform.TransformPoint(charCenters[i]));
            bool inside = rect.Contains(screenCenter);
            if (inside != charSelected[i])
            {
                charSelected[i] = inside;
                int src = charSourceIndices[i];
                if (src >= 0 && src < sourceSelected.Length)
                {
                    sourceSelected[src] = inside;
                    // Reveal a newly selected character (playing its appearance effect);
                    // hide a deselected one instantly.
                    if (selectedTextAnimator != null)
                        selectedTextAnimator.SetVisibilityChar(src, inside, canPlayEffects: inside);
                }
                changed = true;
                if (inside) selectedAny = true;
            }
        }

        // One sound per update, even if a fast drag selects several characters at once.
        if (selectedAny) PlayCharSelectSound();
        if (changed) RebuildTexts();
        UpdateSelectionBoxVisual(screenPos);
    }

    void EndSelection()
    {
        string selected = BuildSelectedString();
        int clueIndex = FindMatchingClue(selected);

        if (clueIndex >= 0)
        {
            // Correct answer: keep the selection visible and resolve once the clip finishes.
            isSelecting = false;
            FadeOutSelectionBox();
            SoundManager.PlayClip(correctSelectionClip, correctSelectionVolume);
            selectedText.color = correctSelectionColor;
            ApplyCorrectSelectionEffect();

            if (PlayClip(clueRuntimes[clueIndex].data.answerClip))
                pendingSolveIndex = clueIndex;
            else
                ResolveClue(clueIndex);
        }
        else
        {
            EndSelectingVisuals();
            FadeOutSelectionBox();
        }
    }

    string BuildSelectedString()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < sentence.Length; i++)
        {
            if (sourceSelected[i]) sb.Append(sentence[i]);
        }
        return sb.ToString().Trim();
    }

    int FindMatchingClue(string selection)
    {
        if (string.IsNullOrEmpty(selection)) return -1;

        for (int i = 0; i < clueRuntimes.Count; i++)
        {
            ClueRuntime rt = clueRuntimes[i];
            if (rt.solved) continue;

            foreach (string pattern in rt.data.acceptedPatterns)
            {
                if (selection == pattern) return i;
            }
        }
        return -1;
    }

    void ResolveClue(int index)
    {
        ClueRuntime rt = clueRuntimes[index];
        rt.solved = true;
        isResolving = true;

        StartCoroutine(ResolveClueRoutine(rt));
    }

    // Eases out the correct-selection effect (keeping the highlight color), transitions the
    // clue into its answer, then animates the remaining (non-selected) sentence characters
    // back in before returning to the plain sentence view. The reveal also eases the
    // highlight color back to default.
    IEnumerator ResolveClueRoutine(ClueRuntime rt)
    {
        yield return EaseOutCorrectSelectionEffect();
        StopCorrectSelectionEffect();
        yield return TransitionClueToAnswer(rt);
        yield return AnimateRemainingTextIn(FinishResolve);
    }

    // Text Animator can't scale a running effect's strength, so this blends each animated
    // character's vertices back toward their resting positions (kept by TMP in its
    // character info) over the ease-out duration. Coroutines resume after every Update, so
    // this runs after the animator has written its mesh for the frame.
    IEnumerator EaseOutCorrectSelectionEffect()
    {
        if (selectedTextAnimator == null || correctSelectionEaseOutDuration <= 0f) yield break;

        for (float elapsed = 0f; elapsed < correctSelectionEaseOutDuration; elapsed += Time.deltaTime)
        {
            BlendSelectedTextTowardRest(Mathf.SmoothStep(0f, 1f, elapsed / correctSelectionEaseOutDuration));
            yield return null;
        }
        BlendSelectedTextTowardRest(1f);
    }

    void BlendSelectedTextTowardRest(float t)
    {
        TMP_TextInfo textInfo = selectedText.textInfo;
        if (textInfo == null) return;

        for (int i = 0; i < textInfo.characterCount; i++)
        {
            TMP_CharacterInfo info = textInfo.characterInfo[i];
            if (!info.isVisible) continue;

            Vector3[] vertices = textInfo.meshInfo[info.materialReferenceIndex].vertices;
            int v = info.vertexIndex;
            vertices[v] = Vector3.Lerp(vertices[v], info.vertex_BL.position, t);
            vertices[v + 1] = Vector3.Lerp(vertices[v + 1], info.vertex_TL.position, t);
            vertices[v + 2] = Vector3.Lerp(vertices[v + 2], info.vertex_TR.position, t);
            vertices[v + 3] = Vector3.Lerp(vertices[v + 3], info.vertex_BR.position, t);
        }
        selectedText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    // A solved clue transitions out to its de-emphasized text, then, once it has fully
    // animated out, its answer transitions in, emphasized and showing its real text, so the
    // clue appears to flow into the answer.
    IEnumerator TransitionClueToAnswer(ClueRuntime rt)
    {
        yield return TransitionClueText(rt.clueBackground, rt.clueForeground, rt.data.clueText, showForeground: false, clueOutEffectTag, clueOutStartSemitones, -clueOutFallSemitones);

        // The answer holds the highlight color while it animates in, then fades back to its
        // base color. The fade runs alongside the rest of the resolve sequence.
        if (rt.answerForeground != null) rt.answerForeground.color = correctSelectionColor;
        yield return TransitionClueText(rt.answerBackground, rt.answerForeground, rt.data.answerText, showForeground: true, answerInEffectTag, answerInStartSemitones, answerInRiseSemitones);
        if (rt.answerForeground != null)
            StartCoroutine(FadeTextColor(rt.answerForeground, correctSelectionColor, rt.answerForegroundBaseColor, answerHighlightFadeDuration));
    }

    static IEnumerator FadeTextColor(TMP_Text text, Color from, Color to, float duration)
    {
        for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
        {
            text.color = Color.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }
        text.color = to;
    }

    // Characters that pause the clue transition (and so get a sound): non-whitespace ones.
    static int CountSoundSteps(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;
        int count = 0;
        foreach (char c in text) if (!char.IsWhiteSpace(c)) count++;
        return count;
    }

    // Plays a clue transition sound for step 'step' (0-based) of 'totalSteps', with its pitch
    // moving from 'startSemitones' by 'deltaSemitones' (negative to fall) across the steps.
    void PlayClueTransitionSound(int step, int totalSteps, float startSemitones, float deltaSemitones)
    {
        AudioClip clip = PickNonRepeatingClip(clueTransitionClips, ref lastClueTransitionClip);
        if (clip == null) return;

        float progress = totalSteps > 1 ? step / (float)(totalSteps - 1) : 0f;
        float semitones = progress * deltaSemitones;
        if (clueTransitionQuantizeToScale)
            semitones = SnapToPentatonic(semitones);

        float pitch = Mathf.Pow(2f, (startSemitones + semitones) / 12f);
        SoundManager.PlayClip(clip, clueTransitionVolume, pitch);
    }

    // Swaps a clue/answer between its background and foreground text one character at a
    // time, left to right. When showing the foreground, each character is revealed with the
    // effect's appearance ({tag}) while its background counterpart is hidden; when hiding the
    // foreground, each character plays the effect's disappearance ({#tag}) while its
    // background counterpart is shown. This mirrors how the sentence's reveal-back effect
    // swaps characters between the selected and deemphasized texts.
    IEnumerator TransitionClueText(TMP_Text background, TMP_Text foreground, string text, bool showForeground, string effectTag, float soundStartSemitones, float soundDeltaSemitones)
    {
        text = text ?? string.Empty;
        TextAnimator_TMP animator = GetOrAddTextAnimator(foreground);
        if (animator == null)
        {
            SetText(background, foreground, text);
            SetEmphasis(background, foreground, showForeground);
            yield break;
        }

        int n = text.Length;
        string backgroundText = background != null ? background.text : string.Empty;
        // The background starts fully shown when revealing the foreground, and fully hidden
        // (behind the still-visible foreground) when hiding it.
        bool[] backgroundHidden = new bool[backgroundText.Length];
        for (int i = 0; i < backgroundHidden.Length; i++) backgroundHidden[i] = !showForeground;
        if (background != null)
        {
            background.text = MaskText(backgroundText, backgroundHidden);
            background.enabled = true;
        }

        foreground.enabled = true;
        // When revealing, the foreground still holds its old text until the animator's next
        // update applies the hidden text below, so keep it transparent for that one frame.
        if (showForeground) StartCoroutine(HideForOneFrame(foreground));
        animator.enabled = true;
        animator.SetAppearancesActive(true);
        animator.SetText(showForeground ? WrapAppearance(text, effectTag) : WrapDisappearance(text, effectTag), hideText: showForeground);
        animator.FirstVisibleCharacter = 0;
        animator.MaxVisibleCharacters = n;

        // The animator applies visibility changes on its next update (coroutines resume after
        // Update), while the background TMP text rebuilds this frame. Each background change is
        // therefore deferred one frame so both texts change on the same rendered frame.
        int backgroundSynced = 0;
        int soundStep = 0;
        int soundTotalSteps = CountSoundSteps(text);
        // With no per-character delay everything transitions at once, so play a single sound.
        if (clueTransitionPerCharDelay <= 0f && n > 0) PlayClueTransitionSound(0, 1, soundStartSemitones, soundDeltaSemitones);
        for (int i = 0; i < n; i++)
        {
            animator.SetVisibilityChar(i, showForeground, canPlayEffects: true);

            // Don't pause on whitespace, which has nothing to animate.
            if (clueTransitionPerCharDelay <= 0f || char.IsWhiteSpace(text[i])) continue;

            PlayClueTransitionSound(soundStep++, soundTotalSteps, soundStartSemitones, soundDeltaSemitones);
            yield return null;
            backgroundSynced = SyncBackground(background, backgroundText, backgroundHidden, backgroundSynced, i + 1, showForeground);

            float elapsed = Time.deltaTime;
            while (elapsed < clueTransitionPerCharDelay)
            {
                yield return null;
                elapsed += Time.deltaTime;
            }
        }

        if (backgroundSynced < n)
        {
            yield return null;
            SyncBackground(background, backgroundText, backgroundHidden, backgroundSynced, n, showForeground);
        }

        // Wait for every appearance/disappearance effect to finish.
        if (showForeground)
            while (!animator.allLettersShown) yield return null;
        else
            while (animator.anyLetterVisible) yield return null;

        if (background != null) background.text = text;
        SetEmphasis(background, foreground, showForeground);
        // A shown foreground keeps its animator enabled so it keeps rendering its characters.
        if (!showForeground) animator.enabled = false;
    }

    // Sets the background's hidden flags for characters [from, to) and re-masks its text.
    // Returns 'to' as the new count of synced characters.
    static int SyncBackground(TMP_Text background, string backgroundText, bool[] backgroundHidden, int from, int to, bool hidden)
    {
        if (background == null) return to;
        for (int i = from; i < to && i < backgroundHidden.Length; i++)
            backgroundHidden[i] = hidden;
        background.text = MaskText(backgroundText, backgroundHidden);
        return to;
    }

    static IEnumerator HideForOneFrame(TMP_Text text)
    {
        text.canvasRenderer.SetAlpha(0f);
        yield return null;
        text.canvasRenderer.SetAlpha(1f);
    }

    static TextAnimator_TMP GetOrAddTextAnimator(TMP_Text text)
    {
        if (text == null) return null;
        TextAnimator_TMP animator = text.GetComponent<TextAnimator_TMP>();
        return animator != null ? animator : text.gameObject.AddComponent<TextAnimator_TMP>();
    }

    // Wraps hidden characters of plain text in a transparent color tag.
    static string MaskText(string text, bool[] hidden)
    {
        var sb = new StringBuilder(text.Length + 32);
        bool hiding = false;
        for (int i = 0; i < text.Length; i++)
        {
            bool shouldHide = i < hidden.Length && hidden[i];
            if (hiding && !shouldHide) { sb.Append(HideCloseTag); hiding = false; }
            if (!hiding && shouldHide) { sb.Append(HideOpenTag); hiding = true; }
            sb.Append(text[i]);
        }
        if (hiding) sb.Append(HideCloseTag);
        return sb.ToString();
    }

    // Reveals the characters that were not part of the selection, playing the reveal
    // appearance effect on each (optionally staggered left-to-right), then waits for the
    // animation to finish. Already-selected characters stay visible without re-animating.
    IEnumerator AnimateRemainingTextIn(System.Action onComplete)
    {
        if (selectedTextAnimator == null)
        {
            selectedText.color = selectedTextDefaultColor;
            onComplete?.Invoke();
            yield break;
        }

        selectedTextAnimator.enabled = true;
        selectedTextAnimator.SetAppearancesActive(true);
        // Load the whole sentence (no masking) wrapped in the reveal appearance effect,
        // hidden, so appearances are available to play as characters are revealed.
        selectedTextAnimator.SetText(WrapAppearance(sentence, revealBackEffectTag), hideText: true);
        selectedTextAnimator.FirstVisibleCharacter = 0;
        selectedTextAnimator.MaxVisibleCharacters = sentence.Length;

        // Keep the already-selected characters shown without re-animating them.
        for (int i = 0; i < sentence.Length; i++)
            selectedTextAnimator.SetVisibilityChar(i, sourceSelected[i], canPlayEffects: false);

        // Reveal the remaining characters spreading outward from the selection: group them
        // by their distance to the nearest selected character and reveal each ring (both
        // sides at once), pausing between rings so the effect radiates from the selection.
        // As each character is revealed in the selected text, its counterpart is hidden in
        // the deemphasized text, mirroring the swap done during selection.
        int n = sentence.Length;
        int[] distance = new int[n];
        int maxDistance = ComputeDistanceToSelection(distance);
        bool[] revealedBack = new bool[n];

        // Ease the selected segment's color from its highlight back to default over the
        // whole spread. Start from the highlight color explicitly in case it drifted.
        selectedText.color = correctSelectionColor;
        float spreadDuration = maxDistance * Mathf.Max(0f, revealBackPerCharDelay);
        float elapsed = 0f;
        // The animator applies visibility changes on its next update (coroutines resume after
        // Update), while the deemphasized TMP text rebuilds this frame. Its masking is
        // therefore deferred one frame so both texts change on the same rendered frame.
        bool deemphasizedPending = false;

        for (int d = 1; d <= maxDistance; d++)
        {
            bool revealedAny = false;
            for (int i = 0; i < n; i++)
            {
                if (sourceSelected[i] || distance[i] != d) continue;
                selectedTextAnimator.SetVisibilityChar(i, true, canPlayEffects: true);
                revealedBack[i] = true;
                revealedAny = true;
            }
            if (!revealedAny) continue;

            PlayRevealStepSound(d, maxDistance);
            deemphasizedPending = true;

            // Advance one spread step, easing the color toward default as time passes.
            float stepEnd = elapsed + revealBackPerCharDelay;
            while (elapsed < stepEnd)
            {
                elapsed += Time.deltaTime;
                float t = spreadDuration > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / spreadDuration)) : 1f;
                selectedText.color = Color.Lerp(correctSelectionColor, selectedTextDefaultColor, t);
                yield return null;

                if (deemphasizedPending)
                {
                    deemphasizedText.text = BuildMaskedSentence(hideSelected: true, alsoHide: revealedBack);
                    deemphasizedPending = false;
                }
            }
        }

        if (deemphasizedPending)
        {
            yield return null;
            deemphasizedText.text = BuildMaskedSentence(hideSelected: true, alsoHide: revealedBack);
        }

        selectedText.color = selectedTextDefaultColor;

        // Wait for every appearance effect to finish before tearing down.
        while (!selectedTextAnimator.allLettersShown)
            yield return null;

        onComplete?.Invoke();
    }

    static readonly int[] PentatonicSemitones = { 0, 2, 4, 7, 9 };

    AudioClip lastRevealStepClip;
    AudioClip lastCharSelectClip;
    AudioClip lastClueTransitionClip;

    void PlayCharSelectSound()
    {
        AudioClip clip = PickNonRepeatingClip(charSelectClips, ref lastCharSelectClip);
        if (clip == null) return;

        float semitones = Random.Range(-charSelectPitchVariationSemitones, charSelectPitchVariationSemitones);
        SoundManager.PlayClip(clip, charSelectVolume, Mathf.Pow(2f, semitones / 12f));
    }

    // Plays the reveal step sound for spread step 'step' (1-based) of 'totalSteps', with
    // its pitch rising across the spread.
    void PlayRevealStepSound(int step, int totalSteps)
    {
        AudioClip clip = PickNonRepeatingClip(revealStepClips, ref lastRevealStepClip);
        if (clip == null) return;

        float progress = totalSteps > 1 ? (step - 1) / (float)(totalSteps - 1) : 0f;
        float semitones = progress * revealStepRiseSemitones;
        if (revealStepQuantizeToScale)
            semitones = SnapToPentatonic(semitones);

        float pitch = Mathf.Pow(2f, (revealStepStartSemitones + semitones) / 12f);
        SoundManager.PlayClip(clip, revealStepVolume, pitch);
    }

    // Picks a random non-null clip from 'clips', avoiding 'last' when possible, and
    // records the pick in 'last'.
    static AudioClip PickNonRepeatingClip(List<AudioClip> clips, ref AudioClip last)
    {
        if (clips == null) return null;

        int candidateCount = 0;
        for (int i = 0; i < clips.Count; i++)
            if (clips[i] != null && clips[i] != last) candidateCount++;

        // Only one distinct clip is available, so repeating it is unavoidable.
        if (candidateCount == 0) return last != null && clips.Contains(last) ? last : null;

        int pick = Random.Range(0, candidateCount);
        for (int i = 0; i < clips.Count; i++)
        {
            AudioClip c = clips[i];
            if (c == null || c == last) continue;
            if (pick-- == 0) { last = c; return c; }
        }
        return null;
    }

    // Rounds a semitone offset down to the nearest major pentatonic scale degree.
    static float SnapToPentatonic(float semitones)
    {
        int octave = Mathf.FloorToInt(semitones / 12f);
        float withinOctave = semitones - octave * 12f;
        int degree = 0;
        for (int i = 0; i < PentatonicSemitones.Length; i++)
            if (PentatonicSemitones[i] <= withinOctave + 0.001f) degree = PentatonicSemitones[i];
        return octave * 12f + degree;
    }

    void FinishResolve()
    {
        isResolving = false;
        ClearCorrectSelectionEffect();
        SetSelecting(false);
    }

    // Fills 'distance' with each character's index distance to the nearest selected
    // character (0 for selected characters) and returns the largest distance found. If
    // nothing is selected, falls back to a left-to-right order.
    int ComputeDistanceToSelection(int[] distance)
    {
        int n = distance.Length;
        const int Far = int.MaxValue / 2;

        // Forward pass: distance to the nearest selected character on the left.
        int last = -1;
        for (int i = 0; i < n; i++)
        {
            if (sourceSelected[i]) { last = i; distance[i] = 0; }
            else distance[i] = last < 0 ? Far : i - last;
        }

        // Backward pass: fold in the nearest selected character on the right.
        last = -1;
        bool hasSelection = false;
        for (int i = n - 1; i >= 0; i--)
        {
            if (sourceSelected[i]) { last = i; distance[i] = 0; hasSelection = true; }
            else if (last >= 0) distance[i] = Mathf.Min(distance[i], last - i);
        }

        if (!hasSelection)
        {
            for (int i = 0; i < n; i++) distance[i] = i + 1;
            return n;
        }

        int maxDistance = 0;
        for (int i = 0; i < n; i++)
            if (!sourceSelected[i] && distance[i] > maxDistance) maxDistance = distance[i];
        return maxDistance;
    }

    void ApplyCorrectSelectionEffect()
    {
        if (selectedTextAnimator == null) return;

        selectedTextAnimator.enabled = true;
        // The correct-selection effect (e.g. wave) is a continuous behavior: <tag>...</tag>.
        SetSelectedText(BuildMaskedSentence(hideSelected: false,
            BehaviorOpen(correctSelectionEffectTag), BehaviorClose(correctSelectionEffectTag)));
    }

    // Shows the selection without the correct-selection effect, leaving the animator
    // enabled (disabling it would leave the text invisible) and the color unchanged.
    void StopCorrectSelectionEffect()
    {
        if (selectedTextAnimator == null) return;

        SetSelectedText(BuildMaskedSentence(hideSelected: false));
    }

    void ClearCorrectSelectionEffect()
    {
        if (selectedTextAnimator == null) return;

        selectedTextAnimator.enabled = false;
    }

    void RebuildTexts()
    {
        deemphasizedText.text = BuildMaskedSentence(hideSelected: true);
        // When an animator is present, the selected text is loaded once in
        // PrepareSelectedTextEffect and revealed per-character via SetVisibilityChar.
        if (selectedTextAnimator != null) return;
        selectedText.text = BuildMaskedSentence(hideSelected: false);
    }

    // Text Animator effect tags: behaviors (continuous) use angle brackets, appearances
    // (one-shot, played when a character is revealed) use curly brackets, and
    // disappearances (one-shot, played when a character is hidden) use {#tag}.
    static string BehaviorOpen(string tag) => string.IsNullOrEmpty(tag) ? null : "<" + tag + ">";
    static string BehaviorClose(string tag) => string.IsNullOrEmpty(tag) ? null : "</" + tag + ">";
    static string WrapAppearance(string text, string tag)
        => string.IsNullOrEmpty(tag) ? text : "{" + tag + "}" + text + "{/}";
    static string WrapDisappearance(string text, string tag)
        => string.IsNullOrEmpty(tag) ? text : "{#" + tag + "}" + text + "{/#" + tag + "}";

    // The selected text is routed through Text Animator (when present) so it manages
    // character visibility itself; assigning its TMP text directly would leave the
    // characters hidden.
    void SetSelectedText(string text)
    {
        if (selectedTextAnimator != null) selectedTextAnimator.SetText(text);
        else selectedText.text = text;
    }

    string BuildMaskedSentence(bool hideSelected, string effectOpenTag = null, string effectCloseTag = null, bool[] alsoHide = null)
    {
        bool useEffect = !string.IsNullOrEmpty(effectOpenTag);

        var sb = new StringBuilder(sentence.Length + 64);
        bool hiding = false;
        bool emphasizing = false;

        for (int i = 0; i < sentence.Length; i++)
        {
            bool shouldHide = sourceSelected[i] == hideSelected;
            if (alsoHide != null && alsoHide[i]) shouldHide = true;
            // The effect decorates the visible (selected) characters only.
            bool shouldEmphasize = useEffect && !shouldHide;

            // Emit closing tags before opening tags to keep regions properly nested.
            if (hiding && !shouldHide) { sb.Append(HideCloseTag); hiding = false; }
            if (emphasizing && !shouldEmphasize) { sb.Append(effectCloseTag); emphasizing = false; }
            if (!emphasizing && shouldEmphasize) { sb.Append(effectOpenTag); emphasizing = true; }
            if (!hiding && shouldHide) { sb.Append(HideOpenTag); hiding = true; }

            sb.Append(sentence[i]);
        }

        if (emphasizing) sb.Append(effectCloseTag);
        if (hiding) sb.Append(HideCloseTag);
        return sb.ToString();
    }

    void UpdateSelectionBoxVisual(Vector2 screenPos)
    {
        if (selectionBox == null) return;

        var parent = (RectTransform)selectionBox.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, dragStart, uiCamera, out Vector2 a);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPos, uiCamera, out Vector2 b);

        selectionBox.localPosition = (a + b) * 0.5f;
        Vector2 size = new Vector2(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y));
        selectionBox.sizeDelta = size;

        if (selectionBoxCanvasGroup != null)
        {
            bool tooSmall = size.x < minSelectionBoxDimension || size.y < minSelectionBoxDimension;
            selectionBoxCanvasGroup.alpha = tooSmall ? 0f : 1f;
        }
    }

    void SetSelecting(bool selecting)
    {
        isSelecting = selecting;

        if (selecting)
        {
            BeginSelectingVisuals();
            return;
        }

        // Cancel any in-progress crossfade and return to the full-sentence view instantly.
        StopCrossfades();

        sentenceText.gameObject.SetActive(true);
        deemphasizedText.gameObject.SetActive(false);
        selectedText.gameObject.SetActive(false);
        SetGroupAlpha(sentenceTextCanvasGroup, 1f);
        SetGroupAlpha(deemphasizedTextCanvasGroup, 1f);
        SetGroupAlpha(selectedTextCanvasGroup, 1f);
        if (selectedTextAnimator != null) selectedTextAnimator.enabled = false;
    }

    // Shows the selecting visuals (deemphasized + selected text), crossfading them in over
    // the still-visible full sentence so the switch isn't an instant pop. The objects are
    // activated immediately so selection logic can run while the fade plays.
    void BeginSelectingVisuals()
    {
        sentenceText.gameObject.SetActive(true);
        deemphasizedText.gameObject.SetActive(true);
        selectedText.gameObject.SetActive(true);
        // The animator must be enabled while the selected text is shown so it reveals
        // (and later animates) the characters it manages.
        if (selectedTextAnimator != null) selectedTextAnimator.enabled = true;

        StopCrossfades();

        SetGroupAlpha(sentenceTextCanvasGroup, 1f);
        SetGroupAlpha(deemphasizedTextCanvasGroup, 0f);
        SetGroupAlpha(selectedTextCanvasGroup, 0f);

        if (selectionCrossfadeDuration > 0f && gameObject.activeInHierarchy)
        {
            StartCoroutine(nameof(CrossfadeToSelectingRoutine));
        }
        else
        {
            FinishSelectingCrossfade();
        }
    }

    IEnumerator CrossfadeToSelectingRoutine()
    {
        float elapsed = 0f;
        while (elapsed < selectionCrossfadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / selectionCrossfadeDuration);
            SetGroupAlpha(sentenceTextCanvasGroup, 1f - t);
            SetGroupAlpha(deemphasizedTextCanvasGroup, t);
            SetGroupAlpha(selectedTextCanvasGroup, t);
            yield return null;
        }

        FinishSelectingCrossfade();
    }

    // Settles the crossfade on its final state: selecting texts fully opaque and the now
    // occluded full sentence hidden (with its alpha restored for the next selection).
    void FinishSelectingCrossfade()
    {
        SetGroupAlpha(deemphasizedTextCanvasGroup, 1f);
        SetGroupAlpha(selectedTextCanvasGroup, 1f);
        sentenceText.gameObject.SetActive(false);
        SetGroupAlpha(sentenceTextCanvasGroup, 1f);
    }

    // Reverses the selecting crossfade: fades the full sentence back in over the still-visible
    // deemphasized/selected text when an incorrect selection is released, then tears the
    // selecting visuals down. The animator stays enabled until the fade finishes so the
    // selected characters keep rendering while they fade out.
    void EndSelectingVisuals()
    {
        isSelecting = false;

        sentenceText.gameObject.SetActive(true);
        deemphasizedText.gameObject.SetActive(true);
        selectedText.gameObject.SetActive(true);

        StopCrossfades();

        SetGroupAlpha(sentenceTextCanvasGroup, 0f);
        SetGroupAlpha(deemphasizedTextCanvasGroup, 1f);
        SetGroupAlpha(selectedTextCanvasGroup, 1f);

        if (selectionCrossfadeDuration > 0f && gameObject.activeInHierarchy)
        {
            StartCoroutine(nameof(CrossfadeToDeselectedRoutine));
        }
        else
        {
            FinishDeselectingCrossfade();
        }
    }

    IEnumerator CrossfadeToDeselectedRoutine()
    {
        float elapsed = 0f;
        while (elapsed < selectionCrossfadeDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / selectionCrossfadeDuration);
            SetGroupAlpha(sentenceTextCanvasGroup, t);
            SetGroupAlpha(deemphasizedTextCanvasGroup, 1f - t);
            SetGroupAlpha(selectedTextCanvasGroup, 1f - t);
            yield return null;
        }

        FinishDeselectingCrossfade();
    }

    // Settles the reverse crossfade: the full sentence fully opaque and the selecting texts
    // hidden (with their alphas restored for the next selection).
    void FinishDeselectingCrossfade()
    {
        sentenceText.gameObject.SetActive(true);
        SetGroupAlpha(sentenceTextCanvasGroup, 1f);
        deemphasizedText.gameObject.SetActive(false);
        selectedText.gameObject.SetActive(false);
        SetGroupAlpha(deemphasizedTextCanvasGroup, 1f);
        SetGroupAlpha(selectedTextCanvasGroup, 1f);
        if (selectedTextAnimator != null) selectedTextAnimator.enabled = false;
    }

    void StopCrossfades()
    {
        StopCoroutine(nameof(CrossfadeToSelectingRoutine));
        StopCoroutine(nameof(CrossfadeToDeselectedRoutine));
    }

    static void SetGroupAlpha(CanvasGroup group, float alpha)
    {
        if (group != null) group.alpha = alpha;
    }

    static CanvasGroup GetOrAddCanvasGroup(TMP_Text text)
    {
        if (text == null) return null;
        CanvasGroup group = text.GetComponent<CanvasGroup>();
        return group != null ? group : text.gameObject.AddComponent<CanvasGroup>();
    }

    // Shows the selection box fully opaque, cancelling any in-progress fade-out.
    void ShowSelectionBox()
    {
        if (selectionBox == null) return;
        StopCoroutine(nameof(FadeSelectionBoxRoutine));
        isFadingSelectionBox = false;
        if (selectionBoxCanvasGroup != null) selectionBoxCanvasGroup.alpha = 1f;
        selectionBox.gameObject.SetActive(true);
    }

    // Fades the selection box out, blocking new selections until the fade completes.
    void FadeOutSelectionBox()
    {
        if (selectionBox == null) return;
        StopCoroutine(nameof(FadeSelectionBoxRoutine));
        StartCoroutine(nameof(FadeSelectionBoxRoutine));
    }

    IEnumerator FadeSelectionBoxRoutine()
    {
        isFadingSelectionBox = true;

        if (selectionBoxCanvasGroup != null && selectionBoxFadeDuration > 0f)
        {
            float startAlpha = selectionBoxCanvasGroup.alpha;
            float elapsed = 0f;
            while (elapsed < selectionBoxFadeDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / selectionBoxFadeDuration);
                selectionBoxCanvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
                yield return null;
            }
            selectionBoxCanvasGroup.alpha = 0f;
        }

        selectionBox.gameObject.SetActive(false);
        if (selectionBoxCanvasGroup != null) selectionBoxCanvasGroup.alpha = 1f;
        isFadingSelectionBox = false;
    }
}
