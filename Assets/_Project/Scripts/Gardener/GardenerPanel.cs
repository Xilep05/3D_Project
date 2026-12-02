using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GardenWise
{
    // owner 5 - Gaston in the top-left corner: his portrait, and under it the key that opens his speech bubble.
    // The bubble reads like the dialogue boxes of adventure games: the text comes in pages, written letter by letter
    // and read out loud; T shows the whole page, then the next one (a small arrow bobs when there is one), then closes.
    // Opening it plays the tips of the day again from the start; a tip the player has done closes it with a "well done".
    // When the AI answers, the bubble gets a soft border in the garden's colours that turns around it.
    // The player only talks to him: hold the talk key, ask, release
    public class GardenerPanel : MonoBehaviour
    {
        [SerializeField] private GardenerDialogue dialogue;
        [Tooltip("Optional: without it the microphone is hidden and nothing is read out loud.")]
        [SerializeField] private GardenerVoice voice;
        [Tooltip("Optional: the tips of the day, and the moment the player has done one.")]
        [SerializeField] private GardenerTips tips;

        [Header("Open / close")]
        [Tooltip("The bubble and the line under it: shown only while open.")]
        [SerializeField] private CanvasGroup bubbleGroup;
        [Tooltip("The key under the portrait: shown only while closed.")]
        [SerializeField] private GameObject openHint;
        [SerializeField] private bool openAtStart;
        [Tooltip("The bubble pops out of Gaston's side, a little past its size and back.")]
        [SerializeField] private float openSeconds = 0.22f;
        [SerializeField] private float closeSeconds = 0.14f;
        [Tooltip("They hop when new tips come in.")]
        [SerializeField] private RectTransform[] portraitParts;

        [Header("Bubble")]
        [SerializeField] private TMP_Text replyText;
        [Tooltip("Clips the reply: as high as the lines written so far, at most Max Lines.")]
        [SerializeField] private LayoutElement replyViewport;
        [SerializeField] private int maxLines = 8;
        [Tooltip("Typewriter speed. 0 = the text appears at once.")]
        [SerializeField] private float charactersPerSecond = 40f;
        [Tooltip("A longer text is cut into pages at the end of a sentence (about 3 lines).")]
        [SerializeField] private int pageCharacters = 140;
        [Tooltip("A press just after a new page is ignored, so a double press does not skip a page unread.")]
        [SerializeField] private float advanceDelay = 0.35f;
        [Tooltip("How long the \"well done\" stays before the bubble closes.")]
        [SerializeField] private float praiseSeconds = 1.5f;
        [Tooltip("{talk} becomes the name of the talk key.")]
        [TextArea]
        [SerializeField] private string idleText = "Hi there! Hold [key]{talk}[/key] and ask me anything about your garden.";

        [Header("Pages: dots, and the key with its arrow when another page follows")]
        [SerializeField] private GameObject pageFooter;
        [SerializeField] private Image[] pageDots;
        [SerializeField] private GameObject nextHint;
        [SerializeField] private Image nextArrow;
        [SerializeField] private TMP_Text nextKeyText;

        [Header("AI bubble: a glowing border while the AI thinks and answers")]
        [SerializeField] private Image aiGlow;
        [SerializeField] private GameObject aiBadge;
        [Tooltip("Turns per second around the bubble while the AI thinks.")]
        [SerializeField] private float thinkingSpeed = 0.55f;
        [Tooltip("Turns per second once it answered: slow, just alive.")]
        [SerializeField] private float answerSpeed = 0.1f;

        [Header("Thinking: hopping fruits and vegetables")]
        [SerializeField] private GameObject waitingGroup;
        [SerializeField] private Image[] iconSlots;
        [Tooltip("Any sprites, any number. They are shown a few at a time, the next ones the next time.")]
        [SerializeField] private Sprite[] thinkingIcons;
        [SerializeField] private float hopHeight = 12f;
        [SerializeField] private float hopSeconds = 0.9f;

        [Header("Alert: the online AI is missing, or no AI could answer")]
        [SerializeField] private GameObject alertGroup;
        [SerializeField] private TMP_Text alertText;

        [Header("Words and keys in the text")]
        [SerializeField] private GardenerMarkup.Style words = new GardenerMarkup.Style();
        [Tooltip("The outline drawn around a key in the text (like the keys under the portrait).")]
        [SerializeField] private Sprite keySprite;

        [Header("Microphone (shown only while open)")]
        [SerializeField] private GameObject voiceGroup;
        [SerializeField] private Image micRing;
        [SerializeField] private Image micIcon;
        [SerializeField] private Image talkKeyFrame;

        [Header("Keys")]
        [Tooltip("Desktop: a key opens the bubble and turns the pages, a key held down to talk, a key closes it.")]
        [SerializeField] private bool keyboardShortcuts = true;
        [Tooltip("Opens the bubble, shows the whole page, the next page, and closes it after the last one.")]
        [SerializeField] private KeyCode typeKey = KeyCode.T;
        [SerializeField] private KeyCode talkKey = KeyCode.V;
        [SerializeField] private KeyCode closeKey = KeyCode.Escape;
        [SerializeField] private TMP_Text typeKeyText;
        [SerializeField] private TMP_Text talkKeyText;
        [SerializeField] private TMP_Text closeKeyText;

        [Header("In the game")]
        [Tooltip("With a GameManager in the scene, Gaston only shows while a level is played (not in the menus).")]
        [SerializeField] private bool onlyWhilePlaying = true;

        // the cream of the frames and keys, and the gold of the game for what is active
        public static readonly Color32 Cream = new Color32(0xE3, 0xE0, 0xBF, 0xFF);
        public static readonly Color32 Gold = new Color32(0xFF, 0xCC, 0x33, 0xFF);

        // what the bubble shows: each kind has its own frame, voice and replay
        public enum Content { Idle, Tips, Answer, Notice, Status, Praise }

        public bool IsOpen { get; private set; }
        public Content Showing { get; private set; }
        public int PageCount { get { return pages.Count; } }
        public int PageIndex { get { return page; } }
        public bool PageComplete { get { return shownCharacters >= totalCharacters; } }
        // the AI is thinking, or the text shown is its answer
        public bool IsAIBubble { get { return Showing == Content.Answer && (dialogue.IsAnswering || answeredByAI); } }
        public int KeysShown { get; private set; }

        private class Page
        {
            public string raw;
            public GardenTip tip;
        }

        private struct KeyBox
        {
            public int lastCharacter;
            public Vector2 centre;
            public Vector2 size;
        }

        private readonly List<Page> pages = new List<Page>();
        private readonly List<KeyBox> keyBoxes = new List<KeyBox>();
        private readonly List<Image> keyFrames = new List<Image>();
        private int page;
        private bool final = true;
        private int version;
        private int spokenVersion = -1;
        private int spokenPage = -1;
        private float pageShownAt;
        private float closeAt = -1f;
        private bool answeredByAI;

        private float shown;
        private float shownCharacters;
        private int totalCharacters;
        private float shownHeight = -1f;
        private float shownTop;
        private Vector2[] iconRestPositions;
        private Vector2[] portraitRest;
        private Vector2 arrowRest;
        private float hopStartedAt = -10f;
        private bool portraitMoved;
        private int nextIcon;
        private bool iconsWereSeen;
        private Material glowMaterial;
        private float glow;
        private float glowTarget;
        private float glowSpeed;
        private float glowTurn;
        private GardenerVoice.VoiceState shownVoiceState;
        private CanvasGroup visibility;
        private bool talkKeyHeld;
        private bool showingVoiceText;

        private void Awake()
        {
            // rich text is on, but GardenerMarkup only lets our own markers through
            replyText.richText = true;
            replyText.parseCtrlCharacters = false;

            iconRestPositions = new Vector2[iconSlots.Length];
            for (int i = 0; i < iconSlots.Length; i++) iconRestPositions[i] = iconSlots[i].rectTransform.anchoredPosition;

            if (portraitParts != null)
            {
                portraitRest = new Vector2[portraitParts.Length];
                for (int i = 0; i < portraitParts.Length; i++) portraitRest[i] = portraitParts[i].anchoredPosition;
            }

            if (nextArrow != null) arrowRest = nextArrow.rectTransform.anchoredPosition;

            typeKeyText.text = KeyName(typeKey);
            talkKeyText.text = KeyName(talkKey);
            closeKeyText.text = KeyName(closeKey);
            if (nextKeyText != null) nextKeyText.text = KeyName(typeKey);

            // its own copy of the glow material: the speed and the shape change per bubble
            if (aiGlow != null)
            {
                glowMaterial = new Material(aiGlow.material);
                aiGlow.material = glowMaterial;
                aiGlow.enabled = false;
            }

            if (aiBadge != null) aiBadge.SetActive(false);

            IsOpen = openAtStart;
            shown = IsOpen ? 1f : 0f;
            ApplyPop();

            waitingGroup.SetActive(false);
            alertGroup.SetActive(false);
            ShowIdle();
            SkipTypewriter();

            // hidden with a CanvasGroup, never switched off: the models keep loading and Gaston can still speak
            visibility = GetComponent<CanvasGroup>();
            if (visibility == null) visibility = gameObject.AddComponent<CanvasGroup>();
        }

        private void OnDestroy()
        {
            if (glowMaterial != null) Destroy(glowMaterial);
        }

        private void OnEnable()
        {
            dialogue.QuestionAsked += HandleQuestionAsked;
            dialogue.ReplyUpdated += HandleReplyUpdated;
            dialogue.ReplyFinished += HandleReplyFinished;
            if (tips != null)
            {
                tips.TipsArrived += HandleTipsArrived;
                tips.TipDone += HandleTipDone;
            }

            GameEvents.GameStateChanged += HandleGameStateChanged;
            ShowIfPlaying(GameManager.Instance != null ? GameManager.Instance.State : GameState.Playing);
        }

        private void OnDisable()
        {
            dialogue.QuestionAsked -= HandleQuestionAsked;
            dialogue.ReplyUpdated -= HandleReplyUpdated;
            dialogue.ReplyFinished -= HandleReplyFinished;
            if (tips != null)
            {
                tips.TipsArrived -= HandleTipsArrived;
                tips.TipDone -= HandleTipDone;
            }

            GameEvents.GameStateChanged -= HandleGameStateChanged;
        }

        private void Update()
        {
            UpdatePop();
            UpdatePortraitHop();
            UpdateOpenHint();
            UpdateVoiceState();
            if (keyboardShortcuts) ReadShortcuts();

            if (shownCharacters < totalCharacters)
            {
                shownCharacters = Mathf.Min(totalCharacters, shownCharacters + charactersPerSecond * Time.unscaledDeltaTime);
                replyText.maxVisibleCharacters = Mathf.FloorToInt(shownCharacters);
            }

            UpdateReplyHeight();
            UpdateKeyFrames();
            UpdateFooter();
            UpdateGlow();
            SpeakPageWhenReady();
            CloseAfterPraise();
            if (waitingGroup.activeInHierarchy) HopIcons();
        }

        // ------------------------------------------------------------------ open, next page, close

        // for a button, and for the game (a controller button in VR for example)
        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        // opens the bubble and plays it again from the start: the tips still to do, or the last thing he said
        public void Open()
        {
            if (!dialogue.IsAnswering)
            {
                if (tips != null && tips.Current.Count > 0) ShowTips(tips.Current);
                else if (Showing == Content.Status || Showing == Content.Praise || pages.Count == 0) ShowIdle();
                else Replay();
            }

            OpenAsItIs();
        }

        // T: opens, shows the whole page at once, then the next page, and closes after the last one
        public void Next()
        {
            if (!IsOpen)
            {
                Open();
                return;
            }

            if (!PageComplete)
            {
                SkipTypewriter();
                return;
            }

            if (Time.unscaledTime - pageShownAt < advanceDelay) return;

            if (page < pages.Count - 1) ShowPage(page + 1);
            else if (final || pages.Count == 0) Close();
        }

        public void Close()
        {
            if (!IsOpen) return;

            IsOpen = false;
            closeAt = -1f;
            if (voice != null) voice.StopSpeaking();
        }

        public bool IsVisible
        {
            get { return visibility == null || visibility.alpha > 0f; }
        }

        private void OpenAsItIs()
        {
            if (IsOpen) return;
            IsOpen = true;
            ApplyPop();
        }

        private void HandleGameStateChanged(GameState state)
        {
            ShowIfPlaying(state);
        }

        private void ShowIfPlaying(GameState state)
        {
            bool show = !onlyWhilePlaying || GameManager.Instance == null || state == GameState.Playing;
            visibility.alpha = show ? 1f : 0f;
            visibility.interactable = show;
            visibility.blocksRaycasts = show;
        }

        private void UpdatePop()
        {
            float target = IsOpen ? 1f : 0f;
            if (shown == target) return;

            float seconds = IsOpen ? openSeconds : closeSeconds;
            shown = seconds <= 0f ? target : Mathf.MoveTowards(shown, target, Time.unscaledDeltaTime / seconds);
            ApplyPop();
        }

        // opening: grows from 85 % to a little past its size and settles (ease-out-back), fully visible early.
        // Closing: quicker, shrinks to 92 % while it fades (ease-in), so it leaves without a bounce
        private void ApplyPop()
        {
            float scale;
            float alpha;
            if (IsOpen)
            {
                scale = Mathf.LerpUnclamped(0.85f, 1f, EaseOutBack(shown));
                alpha = Mathf.Clamp01(shown * 2.5f);
            }
            else
            {
                float t = 1f - shown;
                float eased = t * t * t;
                scale = Mathf.Lerp(1f, 0.92f, eased);
                alpha = 1f - eased;
            }

            bubbleGroup.alpha = alpha;
            bubbleGroup.transform.localScale = Vector3.one * scale;
            bubbleGroup.interactable = bubbleGroup.blocksRaycasts = IsOpen;
            bubbleGroup.gameObject.SetActive(shown > 0f || IsOpen);

            openHint.SetActive(!IsOpen);
            voiceGroup.SetActive(IsOpen && voice != null);
        }

        private static float EaseOutBack(float t)
        {
            const float overshoot = 1.4f;
            float u = t - 1f;
            return 1f + (overshoot + 1f) * u * u * u + overshoot * u * u;
        }

        // a small hop of the portrait: "I have something for you"
        private void Hop()
        {
            hopStartedAt = Time.unscaledTime;
        }

        private void UpdatePortraitHop()
        {
            if (portraitRest == null) return;

            float t = (Time.unscaledTime - hopStartedAt) / 0.25f;
            bool hopping = t >= 0f && t < 2f;
            if (!hopping && !portraitMoved) return;

            // two little hops, the second one lower
            float height = !hopping ? 0f : t < 1f ? Mathf.Sin(t * Mathf.PI) * 10f : Mathf.Sin((t - 1f) * Mathf.PI) * 4f;
            for (int i = 0; i < portraitParts.Length; i++) portraitParts[i].anchoredPosition = portraitRest[i] + Vector2.up * height;
            portraitMoved = hopping;
        }

        // closed with tips waiting: the key under the portrait glows gold, slowly
        private void UpdateOpenHint()
        {
            if (IsOpen || typeKeyText == null) return;

            bool waiting = tips != null && tips.Current.Count > 0;
            float pulse = waiting ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f) : 0f;
            Color colour = Color.Lerp(Cream, Gold, pulse);
            typeKeyText.color = colour;
            Graphic frame = typeKeyText.transform.parent != null ? typeKeyText.transform.parent.GetComponent<Image>() : null;
            if (frame != null) frame.color = colour;
        }

        // ------------------------------------------------------------------ keyboard (desktop)

        // T: open, next page, close. V held down: talk, released: Gaston listens to what was said. Esc: close
        private void ReadShortcuts()
        {
            if (!IsVisible) return;

            if (Input.GetKeyDown(closeKey) && IsOpen) Close();
            else if (Input.GetKeyDown(typeKey)) Next();

            if (voice == null) return;
            if (Input.GetKeyDown(talkKey))
            {
                talkKeyHeld = true;
                OpenAsItIs();
                voice.StartListening();
                ShowVoiceProblem();
            }
            else if (talkKeyHeld && Input.GetKeyUp(talkKey))
            {
                talkKeyHeld = false;
                voice.StopListening();
            }
        }

        private string IdleText
        {
            get { return idleText.Replace("{talk}", KeyName(talkKey)); }
        }

        private static string KeyName(KeyCode key)
        {
            switch (key)
            {
                case KeyCode.Escape: return "Esc";
                case KeyCode.Return: return "Enter";
                case KeyCode.Space: return "Space";
                case KeyCode.Tab: return "Tab";
                default: return key.ToString().Replace("Alpha", "");
            }
        }

        // ------------------------------------------------------------------ tips of the day

        private void HandleTipsArrived(IReadOnlyList<GardenTip> newTips)
        {
            Hop();

            // an answer being written or read is not cut: the key under the portrait glows, the tips wait
            if (dialogue.IsAnswering || (IsOpen && Showing == Content.Answer)) return;

            ShowTips(newTips);
            OpenAsItIs();
        }

        // the player did what a tip asked: "well done", then the bubble closes by itself
        private void HandleTipDone(GardenTip tip, string praise)
        {
            if (IsOpen && Showing == Content.Tips)
            {
                alertGroup.SetActive(false);
                ShowText(Content.Praise, "[green]" + praise + "[/green]", true);
                closeAt = Time.unscaledTime + praiseSeconds;
            }
            else
            {
                Hop();
            }
        }

        private void CloseAfterPraise()
        {
            if (Showing != Content.Praise || closeAt < 0f || Time.unscaledTime < closeAt) return;

            // let him finish his two words, but never wait long
            if (voice != null && voice.IsSpeaking && Time.unscaledTime < closeAt + 2f) return;
            Close();
        }

        private void ShowTips(IReadOnlyList<GardenTip> list)
        {
            pages.Clear();
            foreach (GardenTip tip in list)
            {
                string text = GardenerMarkup.FromTextMeshPro(tip.text, words);
                foreach (string piece in GardenerMarkup.Paginate(text, pageCharacters)) pages.Add(new Page { raw = piece, tip = tip });
            }

            alertGroup.SetActive(false);
            Begin(Content.Tips, true);
        }

        // ------------------------------------------------------------------ dialogue events

        private void HandleQuestionAsked(string question)
        {
            Showing = Content.Answer;
            pages.Clear();
            page = 0;
            final = false;
            answeredByAI = false;
            version++;
            shownCharacters = 0f;
            totalCharacters = 0;
            closeAt = -1f;
            showingVoiceText = false;
            alertGroup.SetActive(false);
            keyBoxes.Clear();
            OpenAsItIs();
            ShowWaiting();
        }

        // only the local model sends its reply piece by piece: the pages fill up, the player stays on his page
        private void HandleReplyUpdated(string replySoFar)
        {
            showingVoiceText = false;
            answeredByAI = true;
            if (Showing != Content.Answer) ShowText(Content.Answer, replySoFar, false);
            else UpdateText(replySoFar, false);
        }

        private void HandleReplyFinished(string reply, GardenerReplySource source)
        {
            showingVoiceText = false;

            // a written line (the level intro): a bubble of its own, read from the start
            if (source == GardenerReplySource.Notice)
            {
                answeredByAI = false;
                alertGroup.SetActive(false);
                ShowText(Content.Notice, reply, true);
                OpenAsItIs();
                return;
            }

            answeredByAI = source == GardenerReplySource.OnlineModel || source == GardenerReplySource.LocalModel;
            if (Showing == Content.Answer && pages.Count > 0) UpdateText(reply, true);
            else ShowText(Content.Answer, reply, true);
            ShowAlert(source);
            OpenAsItIs();
        }

        // the player must know when the online AI is not used (the local AI is slower and simpler), and when no AI answered
        private void ShowAlert(GardenerReplySource source)
        {
            string text = null;
            if (source == GardenerReplySource.Unavailable)
                text = "No AI available";
            else if (source == GardenerReplySource.LocalModel)
                text = dialogue.OnlineConfigured ? "Online AI unavailable: local AI" : "Online AI not set up: local AI";

            alertGroup.SetActive(text != null);
            if (text != null) alertText.text = text;
        }

        // ------------------------------------------------------------------ pages

        private void ShowIdle()
        {
            ShowText(Content.Idle, IdleText, true);
        }

        private void ShowStatus(string text)
        {
            alertGroup.SetActive(false);
            ShowText(Content.Status, text, true);
            SkipTypewriter();
        }

        // a new text, from its first page
        private void ShowText(Content kind, string raw, bool isFinal)
        {
            pages.Clear();
            AddPages(raw, isFinal);
            Begin(kind, isFinal);
        }

        private void Begin(Content kind, bool isFinal)
        {
            Showing = kind;
            final = isFinal;
            closeAt = -1f;
            Replay();
        }

        private void Replay()
        {
            version++;
            ShowPage(0);
        }

        // the same text with more words (the local AI writes piece by piece): the page and the letters shown stay
        private void UpdateText(string raw, bool isFinal)
        {
            pages.Clear();
            AddPages(raw, isFinal);
            final = isFinal;
            page = Mathf.Clamp(page, 0, Mathf.Max(0, pages.Count - 1));
            Render();
        }

        private void AddPages(string raw, bool isFinal)
        {
            if (!isFinal) raw = GardenerMarkup.WithoutUnfinishedMarker(raw);
            foreach (string piece in GardenerMarkup.Paginate(raw, pageCharacters)) pages.Add(new Page { raw = piece });
        }

        private void ShowPage(int index)
        {
            page = Mathf.Clamp(index, 0, Mathf.Max(0, pages.Count - 1));
            shownCharacters = 0f;
            pageShownAt = Time.unscaledTime;
            Render();
        }

        private void Render()
        {
            HideWaiting();
            replyViewport.gameObject.SetActive(true);

            string raw = pages.Count > 0 ? pages[page].raw : "";
            bool beingWritten = !final && page == pages.Count - 1;
            replyText.text = GardenerMarkup.ToRichText(raw, words, beingWritten);
            replyText.ForceMeshUpdate(true);
            totalCharacters = replyText.textInfo.characterCount;

            if (charactersPerSecond <= 0f) shownCharacters = totalCharacters;
            shownCharacters = Mathf.Min(shownCharacters, totalCharacters);
            replyText.maxVisibleCharacters = Mathf.FloorToInt(shownCharacters);
            FindKeys();
            UpdateReplyHeight();
        }

        // he reads each page when it comes (an AI page once it is complete)
        private void SpeakPageWhenReady()
        {
            if (voice == null || !voice.SpeaksReplies || !IsOpen || pages.Count == 0) return;
            if (Showing == Content.Idle || Showing == Content.Status) return;
            if (spokenVersion == version && spokenPage == page) return;
            if (!final && page == pages.Count - 1) return;

            spokenVersion = version;
            spokenPage = page;
            voice.Speak(GardenerMarkup.ToSpokenText(pages[page].raw));
        }

        // the dots say how many pages; the key and its arrow say "there is more", only once the page is all written
        private void UpdateFooter()
        {
            if (pageFooter == null) return;

            bool several = pages.Count > 1;
            bool more = PageComplete && page < pages.Count - 1 && waitingGroup != null && !waitingGroup.activeSelf;
            pageFooter.SetActive(IsOpen && (several || more));
            if (!pageFooter.activeSelf) return;

            for (int i = 0; i < pageDots.Length; i++)
            {
                bool used = several && i < pages.Count;
                pageDots[i].gameObject.SetActive(used);
                if (!used) continue;

                bool current = i == page;
                Color colour = Cream;
                colour.a = current ? 1f : 0.35f;
                pageDots[i].color = colour;
                pageDots[i].rectTransform.localScale = Vector3.one * (current ? 1.3f : 1f);
            }

            nextHint.SetActive(more);
            if (!more || nextArrow == null) return;

            // bobs down and back, and breathes a little: "press to go on"
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 0.9f);
            nextArrow.rectTransform.anchoredPosition = arrowRest + Vector2.down * (3f * wave);
            Color arrowColour = Cream;
            arrowColour.a = Mathf.Lerp(0.6f, 1f, wave);
            nextArrow.color = arrowColour;
        }

        // shows the whole page at once (T while it is written, and the self-check)
        public void SkipTypewriter()
        {
            shownCharacters = totalCharacters;
            replyText.maxVisibleCharacters = totalCharacters;
            UpdateReplyHeight();
        }

        // number of lines written so far (at least one): the bubble grows with them
        public int ShownLines
        {
            get
            {
                TMP_TextInfo info = replyText.textInfo;
                int visible = Mathf.Min(Mathf.FloorToInt(shownCharacters), info.characterCount);
                return visible <= 0 ? 1 : info.characterInfo[visible - 1].lineNumber + 1;
            }
        }

        // as high as the lines written, at most maxLines; beyond that the text scrolls up to show the last ones.
        // Measured on the text itself (top of the first line shown to the bottom of the last one)
        private void UpdateReplyHeight()
        {
            if (!replyViewport.gameObject.activeSelf) return;

            TMP_TextInfo info = replyText.textInfo;
            int lines = Mathf.Min(ShownLines, info.lineCount);
            float top = 0f;
            float height = replyText.fontSize * 1.45f;

            if (lines > 0)
            {
                int first = Mathf.Max(0, lines - maxLines);
                top = first == 0 ? 0f : info.lineInfo[first].ascender;
                height = top - info.lineInfo[lines - 1].descender;
            }

            // past maxLines the height stays the same but the text moves up: check both
            height = Mathf.Ceil(height);
            if (Mathf.Approximately(height, shownHeight) && Mathf.Approximately(top, shownTop)) return;

            shownHeight = height;
            shownTop = top;
            replyViewport.preferredHeight = height;
            replyText.rectTransform.anchoredPosition = new Vector2(0f, -top);
        }

        // ------------------------------------------------------------------ keys drawn in the text

        // each [key] of the text gets the cream outline of the keys under the portrait, measured on its letters
        private void FindKeys()
        {
            keyBoxes.Clear();
            TMP_TextInfo info = replyText.textInfo;

            for (int i = 0; i < info.linkCount; i++)
            {
                TMP_LinkInfo link = info.linkInfo[i];
                if (link.GetLinkID() != GardenerMarkup.KeyLink || link.linkTextLength <= 0) continue;

                int first = link.linkTextfirstCharacterIndex;
                int last = first + link.linkTextLength - 1;
                if (last >= info.characterCount) continue;

                float left = float.MaxValue;
                float right = float.MinValue;
                for (int c = first; c <= last; c++)
                {
                    left = Mathf.Min(left, info.characterInfo[c].bottomLeft.x);
                    right = Mathf.Max(right, info.characterInfo[c].topRight.x);
                }

                TMP_CharacterInfo start = info.characterInfo[first];
                float top = start.ascender;
                float bottom = start.descender;
                float height = top - bottom;
                float width = Mathf.Max(right - left + 16f, height * 0.95f);

                keyBoxes.Add(new KeyBox
                {
                    lastCharacter = last,
                    centre = new Vector2((left + right) * 0.5f, (top + bottom) * 0.5f),
                    size = new Vector2(width, height)
                });
            }
        }

        // shown once their letters are written
        private void UpdateKeyFrames()
        {
            int shownKeys = 0;
            if (keySprite != null)
            {
                while (keyFrames.Count < keyBoxes.Count) keyFrames.Add(CreateKeyFrame());

                int visible = replyText.maxVisibleCharacters;
                for (int i = 0; i < keyFrames.Count; i++)
                {
                    bool show = i < keyBoxes.Count && visible > keyBoxes[i].lastCharacter && replyViewport.gameObject.activeSelf;
                    if (keyFrames[i].gameObject.activeSelf != show) keyFrames[i].gameObject.SetActive(show);
                    if (!show) continue;

                    shownKeys++;
                    RectTransform rect = keyFrames[i].rectTransform;
                    rect.anchoredPosition = keyBoxes[i].centre;
                    rect.sizeDelta = keyBoxes[i].size;
                }
            }

            KeysShown = shownKeys;
        }

        private Image CreateKeyFrame()
        {
            GameObject created = new GameObject("Key", typeof(RectTransform), typeof(Image));
            created.layer = replyText.gameObject.layer;

            RectTransform rect = (RectTransform)created.transform;
            rect.SetParent(replyText.transform, false);
            rect.anchorMin = rect.anchorMax = replyText.rectTransform.pivot;
            rect.pivot = new Vector2(0.5f, 0.5f);

            Image frame = created.GetComponent<Image>();
            frame.sprite = keySprite;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 2f;
            frame.color = words.key;
            frame.raycastTarget = false;
            created.SetActive(false);
            return frame;
        }

        // ------------------------------------------------------------------ AI border

        // thinking: the colours run fast around the bubble and breathe; answered: slow, and the "AI" badge.
        // A written line, a tip, or "no AI available" keep the plain cream frame
        private void UpdateGlow()
        {
            bool thinking = Showing == Content.Answer && dialogue.IsAnswering;
            glowTarget = IsAIBubble ? 1f : 0f;
            if (aiBadge != null && aiBadge.activeSelf != (glowTarget > 0f)) aiBadge.SetActive(glowTarget > 0f);
            if (aiGlow == null) return;

            glow = Mathf.MoveTowards(glow, glowTarget, Time.unscaledDeltaTime / 0.3f);
            aiGlow.enabled = glow > 0.001f;
            if (!aiGlow.enabled) return;

            float breathing = thinking ? 0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 4f) : 0.85f;
            Color colour = aiGlow.color;
            colour.a = glow * breathing;
            aiGlow.color = colour;

            glowSpeed = Mathf.Lerp(glowSpeed, thinking ? thinkingSpeed : answerSpeed, Time.unscaledDeltaTime * 3f);
            glowTurn = Mathf.Repeat(glowTurn + glowSpeed * Time.unscaledDeltaTime, 1f);
            if (glowMaterial == null) return;

            Rect area = aiGlow.rectTransform.rect;
            glowMaterial.SetFloat("_Turn", glowTurn);
            glowMaterial.SetFloat("_Aspect", area.height > 1f ? area.width / area.height : 1f);
        }

        // ------------------------------------------------------------------ thinking icons

        private void ShowWaiting()
        {
            replyViewport.gameObject.SetActive(false);
            shownHeight = -1f;

            bool hasIcons = thinkingIcons != null && thinkingIcons.Length > 0;
            for (int i = 0; i < iconSlots.Length; i++)
            {
                iconSlots[i].enabled = hasIcons;
                if (hasIcons) iconSlots[i].sprite = thinkingIcons[(nextIcon + i) % thinkingIcons.Length];
            }

            iconsWereSeen = false;
            waitingGroup.SetActive(true);
        }

        private void HideWaiting()
        {
            if (!waitingGroup.activeSelf) return;

            // the list only moves on when the icons were really on screen (an offline answer hides them at once)
            if (iconsWereSeen && thinkingIcons != null && thinkingIcons.Length > 0)
            {
                nextIcon = (nextIcon + iconSlots.Length) % thinkingIcons.Length;
            }

            waitingGroup.SetActive(false);
        }

        // a hop in a few steps, not a smooth curve, like the pixel-art fruits
        private void HopIcons()
        {
            iconsWereSeen = true;

            for (int i = 0; i < iconSlots.Length; i++)
            {
                float phase = Mathf.Repeat(Time.unscaledTime - i * 0.12f, hopSeconds) / hopSeconds;
                float height = phase < 0.125f || phase >= 0.5f ? 0f : (phase >= 0.25f && phase < 0.375f ? hopHeight : hopHeight * 0.5f);
                iconSlots[i].rectTransform.anchoredPosition = iconRestPositions[i] + Vector2.up * height;
            }
        }

        // ------------------------------------------------------------------ microphone

        // for the microphone button: one click to talk, one click when finished
        public void ToggleMicrophone()
        {
            if (voice == null) return;
            voice.ToggleListening();
            ShowVoiceProblem();
        }

        // the microphone did not start (models still loading, no microphone, refused by the system): say why at once,
        // otherwise the bubble opens and nothing happens
        private void ShowVoiceProblem()
        {
            if (voice.State != GardenerVoice.VoiceState.Idle || voice.LastProblem.Length == 0 || dialogue.IsAnswering) return;
            OpenAsItIs();
            ShowStatus(voice.LastProblem);
        }

        private void UpdateVoiceState()
        {
            if (voice == null || voice.State == shownVoiceState) return;

            shownVoiceState = voice.State;
            bool listening = shownVoiceState == GardenerVoice.VoiceState.Listening;
            Color colour = listening ? (Color)Gold : Cream;
            micRing.color = colour;
            micIcon.color = colour;
            talkKeyFrame.color = colour;
            talkKeyText.color = colour;

            if (listening)
            {
                OpenAsItIs();
                ShowStatus(talkKeyHeld
                    ? "I'm listening… release [key]" + KeyName(talkKey) + "[/key] when you're done."
                    : "I'm listening… click the microphone when you're done.");
                showingVoiceText = true;
            }
            else if (shownVoiceState == GardenerVoice.VoiceState.Transcribing)
            {
                ShowStatus("Let me write that down…");
                showingVoiceText = true;
            }
            else if (showingVoiceText)
            {
                showingVoiceText = false;
                // nothing was understood: say why instead of leaving "I'm listening" in the bubble
                if (voice.LastProblem.Length > 0) ShowStatus(voice.LastProblem);
                else
                {
                    ShowIdle();
                    SkipTypewriter();
                }
            }
        }
    }


    // turns Gaston's text into safe TextMesh Pro text.
    // Only our markers become styles: [green] [gold] [water] [frost] [heat] [danger] are colours, [key] is a key drawn
    // like the ones under the portrait. Everything else is shown exactly as written: no HTML and no TextMesh Pro tag
    // coming from the model is ever interpreted. The French markers of the first version ([vert], [or]) still work.
    // With a Style, the words of the garden colour themselves (water in blue, frost, heat, plants, tools)
    // and "(6)" or "key 6" become keys
    public static class GardenerMarkup
    {
        public const string KeyLink = "key";

        [Serializable]
        public class Style
        {
            public Color green = new Color32(0x9B, 0xE0, 0x7A, 0xFF);
            public Color gold = new Color32(0xFF, 0xCC, 0x33, 0xFF);
            [Tooltip("Watering, dry or wet soil, rain.")]
            public Color water = new Color32(0x7C, 0xC8, 0xF2, 0xFF);
            [Tooltip("Frost, cold, winter.")]
            public Color frost = new Color32(0xCF, 0xEF, 0xFF, 0xFF);
            [Tooltip("Heat, sun, summer.")]
            public Color heat = new Color32(0xFF, 0xB0, 0x60, 0xFF);
            [Tooltip("A plant that dies, pests.")]
            public Color danger = new Color32(0xFF, 0x9E, 0x8F, 0xFF);
            public Color plant = new Color32(0xB5, 0xE4, 0x8C, 0xFF);
            public Color tool = new Color32(0xE3, 0xB5, 0x87, 0xFF);
            [Tooltip("The letter of a key, inside its outline.")]
            public Color key = new Color32(0xE3, 0xE0, 0xBF, 0xFF);
            [Tooltip("The words of the garden colour themselves, once each: water, frost, heat, plants, tools.")]
            public bool lexicon = true;
            [Tooltip("\"(6)\", \"(key 6)\" and \"key 6\" become a drawn key.")]
            public bool autoKeys = true;

            public Color Of(string marker)
            {
                switch (marker)
                {
                    case "green": return green;
                    case "water": return water;
                    case "frost": return frost;
                    case "heat": return heat;
                    case "danger": return danger;
                    default: return gold;
                }
            }
        }

        private const string Names = "green|gold|water|frost|heat|danger|key";
        private static readonly string[] MarkerNames = { "green", "gold", "water", "frost", "heat", "danger", "key" };

        private static readonly Regex Opening = new Regex(@"\[(" + Names + @")\]", RegexOptions.IgnoreCase);
        private static readonly Regex AnyMarker = new Regex(@"\[(/?)(" + Names + @")\]", RegexOptions.IgnoreCase);
        private static readonly Regex MarkerPattern = new Regex(@"\[/?(" + Names + @")\]|\*\*", RegexOptions.IgnoreCase);
        private static readonly Regex OldGreen = new Regex(@"\[(/?)vert\]", RegexOptions.IgnoreCase);
        private static readonly Regex OldGold = new Regex(@"\[(/?)or\]", RegexOptions.IgnoreCase);
        private static readonly Regex KeyMarker = new Regex(@"\[key\]([^\[\]]{1,12})\[/key\]", RegexOptions.IgnoreCase);

        // markers left alone in the text, the ** some models add around words, and the only tag that could end a <noparse> block
        private static readonly Regex Leftovers = new Regex(@"\[/?(" + Names + @")\]|\*\*|</noparse>", RegexOptions.IgnoreCase);

        // a model sometimes forgets the "]" of an opening marker: "[goldlettuce[/gold]"
        private static readonly Regex BrokenOpening = new Regex(@"\[(" + Names + @")([^\[\]]{1,40})\[/\1\]", RegexOptions.IgnoreCase);

        // "(6)", "(key 6)", "(Esc)", "key 6": the keys written in the tips of the day
        private static readonly Regex AutoKey = new Regex(@"\((?:[Kk]ey\s+)?(\d|[A-Z]|Esc|Space|Tab|Shift|Enter)\)|\b[Kk]ey\s+(\d)\b");

        // the words of the garden, the longest first; tools before water ("watering can")
        private static readonly Regex Lexicon = new Regex(
            @"\b(?:" +
            @"(?<tool>watering cans?|seed bags?|frost fleeces?|harvest baskets?|drip (?:kits?|lines?)|mulch(?:ed|ing)?|compost(?:ed)?|baskets?|fleeces?)|" +
            @"(?<water>water(?:ing|ed|s)?|hydrat\w*|moist(?:ure)?|thirsty|dry|drier|dries|dried|soggy|wet|rain\w*|droughts?|puddles?)|" +
            @"(?<frost>frost\w*|cold(?:er)?|freez\w*|chill\w*|icy|winter)|" +
            @"(?<heat>heat ?waves?|heat|hot(?:ter)?|sun(?:ny|shine)?|scorch\w*|evaporat\w*|summer)|" +
            @"(?<danger>dead|dying|dies|die|wilt\w*|rot(?:s|ting|ten)?|pests?|sick)|" +
            @"(?<plant>tomato(?:es)?|lettuces?|radish(?:es)?|carrots?|basil|strawberr(?:y|ies)|pumpkins?|zucchinis?|seedlings?|sprouts?)" +
            @")\b", RegexOptions.IgnoreCase);

        private static readonly string[] LexiconGroups = { "tool", "water", "frost", "heat", "danger", "plant" };

        // the colours the tips of the day write with TextMesh Pro, and the colours of our markers
        private static readonly Regex TmpColour = new Regex(@"<color=#?([0-9A-Fa-f]{6})(?:[0-9A-Fa-f]{2})?>(.*?)</color>", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        private static readonly Regex TmpTag = new Regex(@"<[^<>]{1,60}>");

        // the end of a sentence, with the markers and quotes that close around it: a page can end there
        private static readonly Regex SentenceEnd = new Regex(@"[.!?…]+(?:\[/(?:" + Names + @")\])*[""”’)]*\s+|\n+", RegexOptions.IgnoreCase);

        private static string Normalise(string raw)
        {
            raw = OldGreen.Replace(raw, "[$1green]");
            raw = OldGold.Replace(raw, "[$1gold]");
            return BrokenOpening.Replace(raw, "[$1]$2[/$1]");
        }

        // the first version: green and gold only, no words coloured on their own
        public static string ToRichText(string raw, Color green, Color gold, bool streaming)
        {
            return ToRichText(raw, new Style { green = green, gold = gold, lexicon = false, autoKeys = false }, streaming);
        }

        // streaming = the text is still being written: a marker not closed yet already styles what follows
        public static string ToRichText(string raw, Style style, bool streaming)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            raw = Normalise(raw);
            if (streaming) raw = WithoutUnfinishedMarker(raw);

            StringBuilder result = new StringBuilder();
            HashSet<string> coloured = new HashSet<string>();
            int position = 0;

            while (position < raw.Length)
            {
                Match open = Opening.Match(raw, position);
                if (!open.Success)
                {
                    AppendPlain(result, raw.Substring(position), style, coloured);
                    break;
                }

                AppendPlain(result, raw.Substring(position, open.Index - position), style, coloured);

                string name = open.Groups[1].Value.ToLowerInvariant();
                string closeMarker = "[/" + name + "]";
                int contentStart = open.Index + open.Length;
                int close = raw.IndexOf(closeMarker, contentStart, StringComparison.OrdinalIgnoreCase);

                if (close < 0)
                {
                    // never closed: styled while the text is coming, plain once the reply is complete
                    string rest = raw.Substring(contentStart);
                    if (streaming) AppendMarked(result, name, rest, style);
                    else AppendPlain(result, rest, style, coloured);
                    break;
                }

                AppendMarked(result, name, raw.Substring(contentStart, close - contentStart), style);
                position = close + closeMarker.Length;
            }

            return result.ToString();
        }

        // the same text without any marker
        public static string ToPlainText(string raw, bool streaming)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            raw = Normalise(raw);
            if (streaming) raw = WithoutUnfinishedMarker(raw);
            return MarkerPattern.Replace(raw, "");
        }

        // for the voice: a key is said "key 6"
        public static string ToSpokenText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            raw = KeyMarker.Replace(Normalise(raw), "key $1");
            raw = MarkerPattern.Replace(raw, "");
            return AutoKey.Replace(raw, match => "key " + (match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value));
        }

        // a tip written for a TextMesh Pro banner: its colours become our markers (the closest one), other tags go
        public static string FromTextMeshPro(string text, Style style)
        {
            if (string.IsNullOrEmpty(text)) return "";
            text = TmpColour.Replace(text, match =>
            {
                string name = Closest(match.Groups[1].Value, style);
                return "[" + name + "]" + match.Groups[2].Value + "[/" + name + "]";
            });
            return TmpTag.Replace(text, "");
        }

        private static string Closest(string hex, Style style)
        {
            Color colour;
            if (!ColorUtility.TryParseHtmlString("#" + hex, out colour)) return "gold";

            // pale blue is frost, deeper blue is water: the hue alone does not tell them apart
            Color.RGBToHSV(colour, out float hue, out float saturation, out float value);
            if (hue > 0.5f && hue < 0.7f) return saturation < 0.4f ? "frost" : "water";

            string best = "gold";
            float bestDistance = float.MaxValue;
            foreach (string name in new[] { "green", "gold", "heat", "danger" })
            {
                Color other = style.Of(name);
                float distance = (other.r - colour.r) * (other.r - colour.r) + (other.g - colour.g) * (other.g - colour.g) + (other.b - colour.b) * (other.b - colour.b);
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = name;
                }
            }

            return best;
        }

        // cuts a text into pages of about maxCharacters (shown letters), at the end of a sentence when it can,
        // else at a space. A marker cut in two is closed at the end of the page and opened again on the next one
        public static List<string> Paginate(string raw, int maxCharacters)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return result;
            raw = Normalise(raw).Replace("\r", "");
            if (maxCharacters <= 0) maxCharacters = int.MaxValue;

            List<string> sentences = new List<string>();
            int from = 0;
            foreach (Match end in SentenceEnd.Matches(raw))
            {
                sentences.Add(raw.Substring(from, end.Index + end.Length - from));
                from = end.Index + end.Length;
            }

            if (from < raw.Length) sentences.Add(raw.Substring(from));

            StringBuilder current = new StringBuilder();
            foreach (string whole in sentences)
            {
                string sentence = whole.Replace("\n", " ");
                if (current.Length > 0 && PlainLength(current + sentence) > maxCharacters)
                {
                    AddPage(result, current.ToString());
                    current.Clear();
                }

                // a sentence longer than a page: cut at a space
                while (PlainLength(sentence) > maxCharacters)
                {
                    int cut = CutBefore(sentence, maxCharacters);
                    AddPage(result, sentence.Substring(0, cut));
                    sentence = sentence.Substring(cut);
                }

                current.Append(sentence);
            }

            AddPage(result, current.ToString());
            CarryMarkers(result);
            return result;
        }

        private static void AddPage(List<string> pages, string text)
        {
            text = text.Trim();
            if (PlainLength(text) > 0) pages.Add(text);
        }

        private static int PlainLength(string text)
        {
            return ToPlainText(text, false).Trim().Length;
        }

        // where to cut so that at most maxCharacters letters come before (markers are not letters): the last space
        private static int CutBefore(string text, int maxCharacters)
        {
            int letters = 0;
            int lastSpace = -1;
            int index = 0;

            while (index < text.Length && letters <= maxCharacters)
            {
                Match marker = AnyMarker.Match(text, index);
                if (marker.Success && marker.Index == index)
                {
                    index += marker.Length;
                    continue;
                }

                if (text[index] == ' ' && letters > 0) lastSpace = index + 1;
                letters++;
                index++;
            }

            if (index >= text.Length) return text.Length;
            return lastSpace > 0 ? lastSpace : Mathf.Max(1, index - 1);
        }

        private static void CarryMarkers(List<string> pages)
        {
            for (int i = 0; i < pages.Count - 1; i++)
            {
                string open = null;
                foreach (Match marker in AnyMarker.Matches(pages[i]))
                {
                    string name = marker.Groups[2].Value.ToLowerInvariant();
                    if (marker.Groups[1].Value.Length == 0) open = name;
                    else if (open == name) open = null;
                }

                if (open == null) continue;
                pages[i] += "[/" + open + "]";
                pages[i + 1] = "[" + open + "]" + pages[i + 1];
            }
        }

        // while streaming, the end of the text can be half a marker ("[gre"): wait for the rest before showing it
        public static string WithoutUnfinishedMarker(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int bracket = raw.LastIndexOf('[');
            if (bracket < 0) return raw;

            string tail = raw.Substring(bracket);
            if (tail.IndexOf(']') >= 0) return raw;

            foreach (string name in MarkerNames)
            {
                foreach (string marker in new[] { "[" + name + "]", "[/" + name + "]" })
                {
                    if (tail.Length < marker.Length && marker.StartsWith(tail, StringComparison.OrdinalIgnoreCase))
                    {
                        return raw.Substring(0, bracket);
                    }
                }
            }

            return raw;
        }

        private static void AppendMarked(StringBuilder result, string name, string text, Style style)
        {
            if (name == "key") AppendKey(result, text, style);
            else AppendColoured(result, text, style.Of(name));
        }

        // outside the markers: the keys and the words of the garden, when the style asks for them
        private static void AppendPlain(StringBuilder result, string text, Style style, HashSet<string> coloured)
        {
            text = Clean(text);
            if (text.Length == 0) return;

            if (!style.autoKeys)
            {
                AppendWords(result, text, style, coloured);
                return;
            }

            int position = 0;
            foreach (Match key in AutoKey.Matches(text))
            {
                AppendWords(result, text.Substring(position, key.Index - position), style, coloured);
                AppendKey(result, key.Groups[1].Success ? key.Groups[1].Value : key.Groups[2].Value, style);
                position = key.Index + key.Length;
            }

            AppendWords(result, text.Substring(position), style, coloured);
        }

        // each word of the garden is coloured the first time it comes, not every time: a hint, not a rainbow
        private static void AppendWords(StringBuilder result, string text, Style style, HashSet<string> coloured)
        {
            if (text.Length == 0) return;
            if (!style.lexicon)
            {
                AppendNoParse(result, text);
                return;
            }

            int position = 0;
            foreach (Match word in Lexicon.Matches(text))
            {
                string lower = word.Value.ToLowerInvariant();
                if (!coloured.Add(lower)) continue;

                AppendNoParse(result, text.Substring(position, word.Index - position));
                AppendColoured(result, word.Value, LexiconColour(word, style));
                position = word.Index + word.Length;
            }

            AppendNoParse(result, text.Substring(position));
        }

        private static Color LexiconColour(Match word, Style style)
        {
            foreach (string group in LexiconGroups)
            {
                if (!word.Groups[group].Success) continue;
                switch (group)
                {
                    case "tool": return style.tool;
                    case "water": return style.water;
                    case "frost": return style.frost;
                    case "heat": return style.heat;
                    case "danger": return style.danger;
                    default: return style.plant;
                }
            }

            return style.gold;
        }

        private static void AppendNoParse(StringBuilder result, string text)
        {
            if (text.Length == 0) return;
            result.Append("<noparse>").Append(text).Append("</noparse>");
        }

        private static void AppendColoured(StringBuilder result, string text, Color colour)
        {
            text = Clean(text);
            if (text.Length == 0) return;

            result.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(colour)).Append("><noparse>")
                  .Append(text).Append("</noparse></color>");
        }

        // a key: its letter in bold cream, a little space around for the outline the panel draws (link "key")
        private static void AppendKey(StringBuilder result, string text, Style style)
        {
            text = Clean(text).Trim();
            if (text.Length == 0) return;
            if (text.Length > 10)
            {
                AppendColoured(result, text, style.gold);
                return;
            }

            result.Append("<space=0.3em><link=\"").Append(KeyLink).Append("\"><color=#").Append(ColorUtility.ToHtmlStringRGB(style.key))
                  .Append("><b><noparse>").Append(text).Append("</noparse></b></color></link><space=0.3em>");
        }

        // removes stray markers and anything that could close our <noparse> block
        private static string Clean(string text)
        {
            string cleaned = Leftovers.Replace(text, "");

            // removing a piece can glue a new one together, so repeat until nothing changes
            while (cleaned != text)
            {
                text = cleaned;
                cleaned = Leftovers.Replace(text, "");
            }

            return cleaned;
        }
    }
}
