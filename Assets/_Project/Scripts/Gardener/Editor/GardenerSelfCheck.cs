using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace GardenWise
{
    // owner 5 - plays Test_Gardener and checks Gaston by itself (menu GardenWise > Gardener):
    // panel, colour markers, offline tips, the real local model, the voice (speech and listening)
    // also runs from the command line: Unity -batchmode -executeMethod GardenWise.GardenerSelfCheck.Run
    // results: Console, and Logs/GardenerSelfCheck_*.png, Logs/GardenerSelfCheck_llm_<model>.txt, Logs/GardenerVoices/*.wav
    [InitializeOnLoad]
    public static class GardenerSelfCheck
    {
        private const string RunningKey = "GardenWise.GardenerSelfCheck.Running";
        private const string StartTimeKey = "GardenWise.GardenerSelfCheck.StartTime";
        private const double TimeoutSeconds = 900.0;
        private const int FramesBeforeChecks = 5;
        private const string LogFolder = "Logs";
        private const string MainScenePath = "Assets/_Project/Scenes/Main.unity";

        private static readonly Color Green = new Color32(0x2F, 0x7D, 0x32, 0xFF);
        private static readonly Color Gold = new Color32(0xB2, 0x6A, 0x00, 0xFF);

        private static readonly List<string> failures = new List<string>();
        private static int checksDone;
        private static int framesInPlayMode;

        // entering play mode reloads the scripts: this picks the run up again on the other side
        static GardenerSelfCheck()
        {
            if (!SessionState.GetBool(RunningKey, false)) return;

            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
            EditorApplication.update += Watchdog;
        }

        [MenuItem("GardenWise/Gardener/Run self-check")]
        public static void Run()
        {
            if (!File.Exists(GardenerBuilder.ScenePath))
            {
                Debug.LogError("[SelfCheck] Scene missing, use GardenWise > Gardener > Build test scene first.");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }

            // GARDENER_CHECK=main: the whole game (Main rebuilt by its builder) instead of the test scene
            if (Environment.GetEnvironmentVariable("GARDENER_CHECK") == "main")
            {
                MainSceneBuilder.Build();
                EditorSceneManager.OpenScene(MainScenePath);
            }
            else
            {
                EditorSceneManager.OpenScene(GardenerBuilder.ScenePath);
            }

            // GARDENER_MODEL=<file.gguf>: try another model for this run only (the scene is not saved)
            string model = Environment.GetEnvironmentVariable("GARDENER_MODEL");
            if (!string.IsNullOrEmpty(model))
            {
                SerializedObject dialogue = new SerializedObject(Object.FindAnyObjectByType<GardenerDialogue>());
                dialogue.FindProperty("modelFile").stringValue = model;
                dialogue.ApplyModifiedPropertiesWithoutUndo();
            }

            // GARDENER_LISTEN=<folder in StreamingAssets>: try another listening model for this run only
            string listen = Environment.GetEnvironmentVariable("GARDENER_LISTEN");
            if (!string.IsNullOrEmpty(listen))
            {
                SerializedObject voice = new SerializedObject(Object.FindAnyObjectByType<GardenerVoice>());
                voice.FindProperty("listenFolder").stringValue = listen;
                voice.ApplyModifiedPropertiesWithoutUndo();
            }

            // GARDENER_SPEAK=<folder in StreamingAssets>: try another voice for this run only
            string speak = Environment.GetEnvironmentVariable("GARDENER_SPEAK");
            if (!string.IsNullOrEmpty(speak))
            {
                SerializedObject voice = new SerializedObject(Object.FindAnyObjectByType<GardenerVoice>());
                voice.FindProperty("speakFolder").stringValue = speak;
                voice.ApplyModifiedPropertiesWithoutUndo();
            }

            SessionState.SetBool(RunningKey, true);
            SessionState.SetFloat(StartTimeKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.playModeStateChanged += HandlePlayModeChanged;
            EditorApplication.update += Watchdog;
            EditorApplication.EnterPlaymode();
        }

        private static void HandlePlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode) return;

            framesInPlayMode = 0;
            EditorApplication.update += WaitThenCheck;
        }

        // lets Awake, OnEnable and Start run before checking anything
        private static void WaitThenCheck()
        {
            framesInPlayMode++;
            if (framesInPlayMode < FramesBeforeChecks) return;

            EditorApplication.update -= WaitThenCheck;
            RunAll();
        }

        private static async void RunAll()
        {
            float volume = AudioListener.volume;
            AudioListener.volume = 0f; // Gaston really speaks during the checks: keep the room quiet

            // GARDENER_CHECK=model: only the model, long list of questions. =voices: one WAV per voice sample.
            // =listen: accuracy of the listening model on those voices
            string only = Environment.GetEnvironmentVariable("GARDENER_CHECK") ?? "";

            try
            {
                if (only == "main") await CheckMainScene();
                else if (only == "model") await CheckModelOnly(false);
                else if (only == "online") await CheckModelOnly(true);
                else if (only == "voices") await CheckVoice(Object.FindAnyObjectByType<GardenerVoice>(), true);
                else if (only == "listen") await CheckListening(Object.FindAnyObjectByType<GardenerVoice>());
                else if (only == "voicelab") await CompareVoiceSettings(Object.FindAnyObjectByType<GardenerVoice>());
                else
                {
                    CheckMarkup();
                    await CheckScene();
                }
            }
            catch (Exception exception)
            {
                failures.Add("Exception: " + exception);
            }

            AudioListener.volume = volume;
            Finish();
        }

        // ------------------------------------------------------------------ colour markers (pure text)

        private static void CheckMarkup()
        {
            Check(Rich("Your [green]lettuce[/green] is [gold]thirsty[/gold].", false) ==
                  "<noparse>Your </noparse><color=#2F7D32><noparse>lettuce</noparse></color><noparse> is </noparse>" +
                  "<color=#B26A00><noparse>thirsty</noparse></color><noparse>.</noparse>",
                "markup: [green] and [gold] become the two colours");
            Check(Rich("Ta [vert]laitue[/vert] a [or]soif[/or].", false) == Rich("Ta [green]laitue[/green] a [gold]soif[/gold].", false),
                "markup: the old [vert] and [or] markers still work");
            Check(Rich("<b>gras</b> <color=red>x</color>", false) == "<noparse><b>gras</b> <color=red>x</color></noparse>",
                "markup: HTML written by the model stays plain text");
            Check(Rich("a</noparse><size=200>b", false) == "<noparse>a<size=200>b</noparse>", "markup: the model cannot close the protection");
            Check(CountOf(Rich("a</nop</noparse>arse><size=200>b", false), "</noparse>") == 1, "markup: nor by hiding the closing tag in two pieces");
            Check(Rich("Hello [gr", true) == "<noparse>Hello </noparse>", "markup: half a marker is hidden while the text is coming");
            Check(Rich("Water it [green]this eve", true) == "<noparse>Water it </noparse><color=#2F7D32><noparse>this eve</noparse></color>",
                "markup: an open marker already colours while the text is coming");

            string unclosed = Rich("Water it [green]this evening", false);
            Check(!unclosed.Contains("<color") && !unclosed.Contains("[green]") && unclosed.Contains("this evening"),
                "markup: a marker never closed gives plain text in the final reply");
            Check(Rich("clear[/gold] water", false) == "<noparse>clear water</noparse>", "markup: a closing marker alone is removed");
            Check(Rich("[GREEN]Radish[/Green]", false) == "<color=#2F7D32><noparse>Radish</noparse></color>", "markup: markers work in upper case too");
            Check(Rich("[blue]x[/blue]", false) == "<noparse>[blue]x[/blue]</noparse>", "markup: an unknown marker is not a colour");
            Check(Rich("", false) == "" && Rich(null, false) == "", "markup: an empty reply gives an empty text");
            Check(GardenerMarkup.ToPlainText("Your [green]lettuce[/green] is [gold]thirsty[/gold] [gr", true) == "Your lettuce is thirsty ",
                "markup: the voice gets the text without any marker");

            // the bubble's style: water, frost, heat markers, keys, the words of the garden, pages
            GardenerMarkup.Style style = new GardenerMarkup.Style();
            string styled = GardenerMarkup.ToRichText("Grab the can [key]2[/key] before the [frost]frost[/frost]!", style, false);
            Check(styled.Contains("<link=\"key\"><color=#E3E0BF><b><noparse>2</noparse></b></color></link>") && styled.Contains("<color=#CFEFFF><noparse>frost</noparse></color>"),
                "markup: [key]2[/key] becomes a drawn key, [frost] the colour of ice");
            string tip = GardenerMarkup.ToRichText("Cover it with a frost fleece (6), its soil is dry. Water it, water again.", style, false);
            Check(tip.Contains("<noparse>6</noparse>") && !tip.Contains("(6)") && tip.Contains("<color=#E3B587><noparse>frost fleece</noparse></color>") &&
                  tip.Contains("<color=#7CC8F2><noparse>dry</noparse></color>") && CountOf(tip, "<color=#7CC8F2><noparse>water</noparse>") + CountOf(tip, "<color=#7CC8F2><noparse>Water</noparse>") == 1,
                "markup: \"(6)\" becomes a key, the garden words colour themselves (tool, water), once each");
            Check(!GardenerMarkup.ToRichText("ratio (22, ideal 50 to 80) at 42 L", style, false).Contains("link"), "markup: numbers in brackets are not keys");
            Check(GardenerMarkup.ToRichText("<b>x</b> [key]</noparse>[/key]", style, false).Contains("<noparse><b>x</b> </noparse>") &&
                  CountOf(GardenerMarkup.ToRichText("[key]a</noparse>b[/key]", style, false), "</noparse>") == 1, "markup: a key cannot break the protection either");
            Check(GardenerMarkup.ToSpokenText("Take the seed bag [key]1[/key], then the fleece (6).") == "Take the seed bag key 1, then the fleece key 6.",
                "markup: the voice says \"key 1\"");
            string fromBanner = GardenerMarkup.FromTextMeshPro("<color=#9FD3FF>Frost tonight!</color> Cover it. <color=#FFB060>Heat wave:</color> mulch. <color=#8EC9FF>Rain</color> <b>x</b>", style);
            Check(fromBanner == "[frost]Frost tonight![/frost] Cover it. [heat]Heat wave:[/heat] mulch. [water]Rain[/water] x",
                "markup: the colours of the tips banner become Gaston's markers: " + fromBanner);

            List<string> pages = GardenerMarkup.Paginate(
                "Your [green]lettuce[/green] is thirsty. Water it this evening, never at noon. [gold]Tomorrow brings a heat wave, so add mulch first and check the barrel before you go.[/gold] Good luck!", 70);
            Check(pages.Count == 3 && pages[0] == "Your [green]lettuce[/green] is thirsty. Water it this evening, never at noon." &&
                  pages.All(page => GardenerMarkup.ToPlainText(page, false).Length <= 70),
                "markup: a long text is cut into pages at the end of sentences, a too long sentence at a space (" + string.Join(" | ", pages) + ")");
            Check(pages.Count == 3 && pages[1].StartsWith("[gold]Tomorrow") && pages[1].EndsWith("barrel[/gold]") && pages[2] == "[gold]before you go.[/gold] Good luck!",
                "markup: a colour cut by a page is closed and opened again");
            Check(GardenerMarkup.Paginate("", 70).Count == 0 && GardenerMarkup.Paginate("Short.", 70).Count == 1, "markup: an empty text has no page, a short one a single page");
        }

        // ------------------------------------------------------------------ the real scene, in play mode

        private static async Task CheckScene()
        {
            GardenerDialogue dialogue = Object.FindAnyObjectByType<GardenerDialogue>();
            GardenerPanel panel = Object.FindAnyObjectByType<GardenerPanel>();
            GardenerVoice voice = Object.FindAnyObjectByType<GardenerVoice>();
            GardenContextBuilder garden = Object.FindAnyObjectByType<GardenContextBuilder>();

            Check(dialogue != null && panel != null && voice != null && garden != null,
                "the scene has Gaston's dialogue, panel, voice and garden context");
            if (failures.Count > 0) return;

            RectTransform root = (RectTransform)panel.transform;
            CanvasGroup bubbleGroup = Field<CanvasGroup>(panel, "bubbleGroup");
            GameObject openHint = Field<GameObject>(panel, "openHint");
            GameObject voiceGroup = Field<GameObject>(panel, "voiceGroup");
            TMP_Text reply = Field<TMP_Text>(panel, "replyText");
            LayoutElement viewport = Field<LayoutElement>(panel, "replyViewport");
            GameObject waiting = Field<GameObject>(panel, "waitingGroup");
            GameObject alert = Field<GameObject>(panel, "alertGroup");
            TMP_Text alertText = Field<TMP_Text>(panel, "alertText");
            TMP_Text typeKey = Field<TMP_Text>(panel, "typeKeyText");
            TMP_Text closeKey = Field<TMP_Text>(panel, "closeKeyText");
            GameObject footer = Field<GameObject>(panel, "pageFooter");
            GameObject nextHint = Field<GameObject>(panel, "nextHint");
            Image aiGlow = Field<Image>(panel, "aiGlow");
            GameObject aiBadge = Field<GameObject>(panel, "aiBadge");
            GardenerTips tips = Field<GardenerTips>(panel, "tips");

            Check(bubbleGroup != null && openHint != null && voiceGroup != null && reply != null && viewport != null && waiting != null &&
                  alert != null && alertText != null && typeKey != null && closeKey != null && footer != null && nextHint != null &&
                  aiGlow != null && aiBadge != null && tips != null && Field<Sprite>(panel, "keySprite") != null,
                "the panel has its bubble, keys, microphone, reply, thinking icons, alert, page footer, AI border and tips");
            if (failures.Count > 0) return;

            RectTransform bubble = (RectTransform)bubbleGroup.transform.Find("Bubble");
            Image frame = bubble.GetComponent<Image>();
            Image fill = bubble.Find("Fill").GetComponent<Image>();
            Transform portrait = root.Find("Portrait");

            int eventsHeard = 0;
            string lastQuestionHeard = null;
            Action<string> listener = asked => { eventsHeard++; lastQuestionHeard = asked; };
            GameEvents.GardenerAsked += listener;

            GardenerReplySource lastSource = GardenerReplySource.Notice;
            string lastReply = "";
            dialogue.ReplyFinished += (text, source) => { lastReply = text; lastSource = source; };

            // 1. as in the Figma mock-up, in the game's green: round portrait top left, cream frames, Inter
            Check(root.anchorMin == new Vector2(0f, 1f) && root.anchorMax == new Vector2(0f, 1f), "Gaston is anchored to the top left corner");
            Check(portrait != null && portrait.GetComponent<Mask>() != null && portrait.GetComponentsInChildren<Image>(true).Any(image => image.sprite != null && image.sprite.name == "gaston_portrait"),
                "his portrait is drawn in a circle");
            Check(ColorUtility.ToHtmlStringRGB(fill.color) == "1C3D2B" && ColorUtility.ToHtmlStringRGB(frame.color) == "E3E0BF",
                "the bubble has the dark green of the game's panels and a cream frame");
            Check(aiGlow.material != null && aiGlow.material.shader.name == "GardenWise/GastonAIGlow" && !aiGlow.enabled && !aiBadge.activeSelf,
                "the AI border uses its shader and is off at first");
            Check(reply.font != null && reply.font.name.StartsWith("Inter-Regular") && ColorUtility.ToHtmlStringRGB(reply.color) == "F5F5E8", "the reply is written in Inter");
            Check(!panel.IsOpen && !bubbleGroup.gameObject.activeSelf && openHint.activeSelf && typeKey.text == "T" && !voiceGroup.activeSelf,
                "closed: only the portrait and the T key, no microphone");
            Capture("GardenerSelfCheck_closed.png");

            panel.Open();
            await WaitUntil(() => bubbleGroup.alpha >= 1f, 3f);
            Check(panel.IsOpen && bubbleGroup.alpha >= 1f && !openHint.activeSelf && voiceGroup.activeSelf && closeKey.text == "Esc",
                "open: the bubble, the microphone with its V key, and Esc to close");
            Check(!waiting.activeSelf && !alert.activeSelf && reply.GetParsedText().Contains("Hold V and ask me"), "before any question: Gaston says to hold V and ask");
            panel.SkipTypewriter();
            await Task.Delay(100);
            Check(panel.KeysShown == 1 && !footer.activeSelf, "the V in the text is drawn like the keys under the portrait; one page, no footer");
            Check(bubbleGroup.GetComponentInChildren<TMP_InputField>(true) == null, "no text field: the player only talks");
            Capture("GardenerSelfCheck_open.png");

            // the smallest bubble: one line of text
            dialogue.Say("Hi there!");
            panel.SkipTypewriter();
            await Task.Delay(100);
            Canvas.ForceUpdateCanvases();
            float oneLine = bubble.rect.height;
            Check(panel.ShownLines == 1 && viewport.preferredHeight > 30f && viewport.preferredHeight < 50f && Mathf.Approximately(bubble.rect.width, 656f),
                "a one-line reply gives the smallest bubble (" + viewport.preferredHeight + " px of text, bubble " + oneLine + " px)");
            Capture("GardenerSelfCheck_oneline.png");

            // 2. the garden context comes from the test garden
            string context = garden.Describe();
            Check(context.Contains("Lettuce") && context.Contains("Radish") && context.Contains("Carrot"), "the context lists the three test plants");
            Check(context.Contains("Tomorrow there will be a heat wave") && context.Contains("42 L"), "the context gives tomorrow's weather and the water left");
            Check(context.Contains("health 2/3") && context.Contains("soil too dry (22, ideal 50 to 80)") && context.Contains("To do: water it"),
                "the context gives the health of a plant and what its soil needs");
            Check(context.Contains("Controls (the player's keys): walk ") && context.Contains("frost fleece " + KeyBindings.GetToolKey(GardenTool.FrostFleece)) &&
                  context.Contains("drip kit " + KeyBindings.GetToolKey(GardenTool.DripKit)), "the context gives the player's real keys for the 7 tools");

            // 3. offline: a question, as the voice sends it once understood
            // (the online model, set up or not on this computer, is checked on its own in part 5)
            dialogue.UseOnlineModel = false;
            dialogue.UseLocalModel = false;
            const string firstQuestion = "Why is my lettuce sad and when should I water it?";
            dialogue.Ask(firstQuestion);

            Check(eventsHeard == 1 && lastQuestionHeard == firstQuestion, "GameEvents.GardenerAsked goes out once, with the question");
            Check(reply.maxVisibleCharacters == 0 && panel.ShownLines == 1, "the reply starts hidden and is written letter by letter, from one line");

            panel.SkipTypewriter();
            string firstReply = reply.GetParsedText();
            Check(firstReply.StartsWith("Sorry, I can't think right now") && firstReply.Contains("not set up") && lastSource == GardenerReplySource.Unavailable,
                "with no AI, Gaston says he cannot answer and why, no pre-written answer");
            Check(alert.activeSelf && alertText.text == "No AI available", "with the alert: no AI available");
            Check(!waiting.activeSelf && !dialogue.IsAnswering, "no loading icons, dialogue free again");
            Capture("GardenerSelfCheck_offline.png");

            dialogue.Ask("   ");
            Check(eventsHeard == 1 && dialogue.QuestionCount == 1, "an empty question is not counted and sends no event");

            for (int i = 0; i < 12; i++) dialogue.Ask("Question " + i);
            panel.SkipTypewriter();
            Check(eventsHeard == 13 && dialogue.QuestionCount == 13, "13 questions in a row are all sent, there is no limit");
            Check(reply.GetParsedText() == firstReply && lastSource == GardenerReplySource.Unavailable && alert.activeSelf,
                "every question without AI gets the same honest answer, never a made-up tip");

            // 4. a model played by the test: thinking, streaming, colours, safety
            Action<string> pushPartial = null;
            Action<string> complete = null;
            string messageSeen = null;
            dialogue.TestModel = (message, onPartial, onDone) => { messageSeen = message; pushPartial = onPartial; complete = onDone; };
            dialogue.UseLocalModel = true;

            dialogue.Ask(firstQuestion);
            Check(messageSeen != null && messageSeen.Contains("Lettuce") && messageSeen.EndsWith(firstQuestion), "the model gets the garden context, then the question");
            Check(waiting.activeSelf && !viewport.gameObject.activeSelf && !alert.activeSelf && dialogue.IsAnswering, "while the AI thinks: hopping icons, no reply, no alert");
            await Task.Delay(400);
            Check(panel.IsAIBubble && aiGlow.enabled && aiGlow.color.a > 0.5f && aiBadge.activeSelf, "while the AI thinks the border glows in the garden's colours, with the AI badge");

            Image[] slots = waiting.GetComponentsInChildren<Image>();
            Check(slots.Length == 4 && slots.All(slot => slot.enabled && slot.sprite != null) && slots.Select(slot => slot.sprite).Distinct().Count() == 4,
                "four different fruits and vegetables hop while Gaston thinks");
            Capture("GardenerSelfCheck_thinking.png");

            pushPartial("Your [green]let");
            Check(!waiting.activeSelf && viewport.gameObject.activeSelf && !alert.activeSelf, "the first words replace the icons, no alert for an AI");
            Check(reply.text.Contains("<color=#9BE07A>") && !reply.text.Contains("[green]"), "a keyword is coloured (light green) as soon as it starts");
            pushPartial("Your [green]lettuce[/green] is thirsty. [go");
            Check(!reply.text.Contains("[go"), "half a marker is never shown");

            complete("Your [green]lettuce[/green] is thirsty. <b>Water</b> it [gold]this evening[/gold]!");
            panel.SkipTypewriter();
            Check(reply.GetParsedText() == "Your lettuce is thirsty. <b>Water</b> it this evening!", "final reply: markers become colours, HTML stays visible as plain text");
            Check(alert.activeSelf && alertText.text.Contains("not set up") && alertText.text.Contains("local AI"),
                "a reply of the local AI says the online AI is not set up");
            Check(panel.IsAIBubble && aiBadge.activeSelf, "an AI reply keeps its glowing border");
            Capture("GardenerSelfCheck_ai.png");

            dialogue.Ask("First question");
            Action<string> lateAnswer = complete;
            dialogue.Ask("Second question");
            lateAnswer("Old answer");
            Check(waiting.activeSelf && dialogue.IsAnswering, "an answer that comes too late is ignored");
            complete("New answer");
            panel.SkipTypewriter();
            Check(reply.GetParsedText() == "New answer", "only the answer to the last question is shown");

            dialogue.Ask("Question during a breakdown");
            complete("");
            panel.SkipTypewriter();
            Check(alert.activeSelf && lastSource == GardenerReplySource.Unavailable && reply.GetParsedText().StartsWith("Sorry"),
                "an empty AI answer: Gaston says he cannot answer, with the alert");

            // a long reply comes in pages, like the dialogue boxes of adventure games: T shows the whole page, then the next
            const string longReply = "Your [green]lettuce[/green] needs water: its soil is at [gold]22[/gold] while it likes between 50 and 80. " +
                                     "Water it gently [green]this evening[/green] with water from the rain barrel, never in the midday sun.";
            dialogue.Ask("A long question");
            complete(longReply);
            await Task.Delay(400);
            Canvas.ForceUpdateCanvases();
            int linesWhileWriting = panel.ShownLines;
            Check(panel.PageCount == 2 && panel.PageIndex == 0 && !panel.PageComplete && footer.activeSelf && !nextHint.activeSelf,
                "a long reply is cut in two pages: two dots, no arrow while the page is written");
            panel.Next();
            await Task.Delay(100);
            Canvas.ForceUpdateCanvases();
            int lines = panel.ShownLines;
            Check(panel.PageComplete && panel.PageIndex == 0 && nextHint.activeSelf, "T while it is written shows the whole page, then the key and its arrow say more follows");
            Check(linesWhileWriting < lines && lines >= 2 && lines <= 4 && bubble.rect.height > oneLine + (lines - 1) * 36f,
                "the bubble grows with the lines written (" + linesWhileWriting + " then " + lines + " lines)");
            Capture("GardenerSelfCheck_long.png");

            panel.Next();
            Check(panel.PageIndex == 1 && reply.maxVisibleCharacters == 0 && reply.GetParsedText().StartsWith("Water it gently"), "T again: the next page, written from its first letter");
            panel.SkipTypewriter();
            panel.Next();
            Check(panel.IsOpen && panel.PageIndex == 1, "a press right after a new page is ignored, so no page is skipped unread");
            await Task.Delay(400);
            Check(!nextHint.activeSelf, "on the last page the arrow is gone");
            panel.Next();
            Check(!panel.IsOpen, "T on the last page closes the bubble");
            await WaitUntil(() => !bubbleGroup.gameObject.activeSelf, 3f);
            Check(bubbleGroup.transform.localScale.x < 1f || !bubbleGroup.gameObject.activeSelf, "it shrinks away as it closes");

            // opening it again plays it from the start; the opening pops slightly past its size
            panel.Open();
            float smallest = bubbleGroup.transform.localScale.x;
            await WaitUntil(() => bubbleGroup.alpha >= 1f, 3f);
            await Task.Delay(300);
            Check(panel.PageIndex == 0 && reply.GetParsedText().StartsWith("Your lettuce") && smallest < 0.9f && Mathf.Approximately(bubbleGroup.transform.localScale.x, 1f),
                "opening again replays the reply from its first page, popping out (from " + smallest.ToString("0.00") + ")");

            // a long written line: pages of three or four lines, never a wall of text
            dialogue.Say(longReply + " " + longReply + " Tomorrow brings a [gold]heat wave[/gold], think about mulch!");
            int pageCount = panel.PageCount;
            int mostLines = 0;
            for (int i = 0; i < pageCount; i++)
            {
                panel.SkipTypewriter();
                await Task.Delay(380);
                Canvas.ForceUpdateCanvases();
                mostLines = Mathf.Max(mostLines, panel.ShownLines);
                panel.Next();
            }

            Check(pageCount >= 3 && mostLines <= 4 && !panel.IsOpen, "a long line is read page by page (" + pageCount + " pages, at most " + mostLines + " lines), then closes");
            panel.Open();
            await WaitUntil(() => bubbleGroup.alpha >= 1f, 3f);

            // 5. an online model played by the test: first choice, and the local model takes over when it fails
            string onlineMessage = null;
            Action<string> onlineDone = null;
            dialogue.TestOnline = (message, onDone) => { onlineMessage = message; onlineDone = onDone; };
            dialogue.UseOnlineModel = true;
            messageSeen = null;

            dialogue.Ask(firstQuestion);
            Check(onlineMessage != null && onlineMessage.Contains("Lettuce") && onlineMessage.EndsWith(firstQuestion) && messageSeen == null,
                "with an online model set up, it gets the question first (the local model waits)");
            onlineDone("Your [green]lettuce[/green] is thirsty, water it [gold]this evening[/gold]!");
            panel.SkipTypewriter();
            Check(lastSource == GardenerReplySource.OnlineModel && !alert.activeSelf && reply.GetParsedText() == "Your lettuce is thirsty, water it this evening!",
                "the online reply is shown with its colours, no alert");
            Check(panel.IsAIBubble, "an online AI reply has the glowing border too");

            dialogue.Ask("Question without internet");
            onlineDone(null);
            Check(messageSeen != null && messageSeen.EndsWith("Question without internet") && dialogue.IsAnswering,
                "when the online model fails, the same question goes to the local model");
            complete("Answer of the local model");
            panel.SkipTypewriter();
            Check(lastSource == GardenerReplySource.LocalModel && alert.activeSelf && alertText.text.Contains("unavailable"),
                "and the alert says the online AI is unavailable, the local AI answered");

            dialogue.UseLocalModel = false;
            dialogue.Ask("Question with nothing");
            onlineDone("");
            panel.SkipTypewriter();
            Check(lastSource == GardenerReplySource.Unavailable && alert.activeSelf && reply.GetParsedText().Contains("does not answer"),
                "with no model answering, Gaston says the online AI does not answer");
            await Task.Delay(400);
            Check(!panel.IsAIBubble && !aiBadge.activeSelf && !aiGlow.enabled, "no AI answered: back to the plain cream frame");

            panel.Close();
            await WaitUntil(() => !bubbleGroup.gameObject.activeSelf, 3f);
            Check(!panel.IsOpen && !bubbleGroup.gameObject.activeSelf && openHint.activeSelf && !voiceGroup.activeSelf, "Esc closes the bubble: back to the portrait and T");
            panel.Open();
            await WaitUntil(() => bubbleGroup.alpha >= 1f, 3f);

            dialogue.UseLocalModel = true;
            dialogue.TestOnline = null;
            dialogue.TestModel = null;
            await CheckOnlineModel(dialogue, panel, () => lastReply, () => lastSource);
            dialogue.UseOnlineModel = false;

            // 5b. the real local model
            await CheckLocalModel(dialogue, panel, () => lastReply, () => lastSource, false);

            // 6. the voice
            await CheckVoice(voice, false);
            await CheckMicrophoneButton(voice, panel);

            // 6b. the tips of the day (UI/GardenHints) go to Gaston: the bubble opens on them, pages, keys, and a tip done closes it
            panel.Close();
            await WaitUntil(() => !bubbleGroup.gameObject.activeSelf, 3f);
            SoilTile basil = new GameObject("SelfCheck_Basil").AddComponent<SoilTile>();
            List<GardenTip> morning = new List<GardenTip>
            {
                new GardenTip("<color=#9FD3FF>Frost tonight!</color> Cover Basil with a frost fleece (6).", GardenTool.FrostFleece, new[] { basil }),
                new GardenTip("Tomato is ready: pick it with the basket (4). Ripe fruit left on the plant goes soft after two days, " +
                              "and a soft tomato is worth nothing at the market.", GardenTool.HarvestBasket, null)
            };
            bool tipsHeard = GameEvents.RaiseTipsShown(morning);
            int tipPages = panel.PageCount;
            Check(tipsHeard && panel.IsOpen && panel.Showing == GardenerPanel.Content.Tips && panel.PageIndex == 0 && tipPages == 3 && tips.Current.Count == 2,
                "the tips of the day open Gaston's bubble, one page each at least (" + tipPages + " pages)");
            panel.SkipTypewriter();
            await Task.Delay(100);
            string tipShown = reply.GetParsedText();
            Check(tipShown.StartsWith("Frost tonight! Cover Basil with a frost fleece") && !tipShown.Contains("(6)") && !tipShown.Contains("<") &&
                  reply.text.Contains("<color=#CFEFFF><noparse>Frost tonight!") && panel.KeysShown == 1,
                "the tip keeps its colour (ice for frost) and its key is drawn: " + tipShown);
            if (voice.CanSpeak)
            {
                bool saidTips = await WaitUntil(() => voice.GetComponent<AudioSource>().isPlaying, 20f);
                Check(saidTips, "Gaston reads the tip out loud");
            }
            Capture("GardenerSelfCheck_tips.png");

            await Task.Delay(400);
            panel.Next();
            Check(panel.PageIndex == 1 && reply.maxVisibleCharacters == 0, "T: the next tip");
            panel.Close();
            await WaitUntil(() => !bubbleGroup.gameObject.activeSelf, 3f);
            panel.Open();
            Check(panel.Showing == GardenerPanel.Content.Tips && panel.PageIndex == 0 && panel.PageCount == tipPages, "opening again plays the tips of the day from the first one");

            // the player covers the basil: well done, and the bubble closes by itself
            basil.SetFleece(true);
            tips.CheckGarden();
            panel.SkipTypewriter();
            Check(panel.Showing == GardenerPanel.Content.Praise && reply.GetParsedText() == "Well covered!" && tips.Current.Count == 1,
                "the fleece is on: Gaston says \"Well covered!\"");
            Capture("GardenerSelfCheck_done.png");
            bool closedAlone = await WaitUntil(() => !panel.IsOpen, 6f);
            Check(closedAlone, "then the bubble closes by itself");
            panel.Open();
            panel.SkipTypewriter();
            Check(panel.Showing == GardenerPanel.Content.Tips && panel.PageCount == 2 && reply.GetParsedText().StartsWith("Tomato is ready"),
                "opening again: only the tip still to do is left");
            voice.StopSpeaking();
            tips.Clear();
            Object.Destroy(basil.gameObject);

            // 7. a new level resets the count
            GameEvents.RaiseGameStateChanged(GameState.LevelIntro);
            Check(dialogue.QuestionCount == 0, "the count goes back to 0 when a level starts");

            // 8. the context builder works with nothing plugged in (as in a scene without the other systems)
            GardenContextBuilder builder = new GameObject("SelfCheck_Builder").AddComponent<GardenContextBuilder>();
            GardenSnapshot empty = builder.Capture();
            Check(empty != null && !empty.weatherKnown && !empty.waterKnown && empty.plants.Count == 0, "the context builder survives missing systems");
            Check(empty.Describe().Contains("no plant yet"), "an empty garden is described as empty");

            GameEvents.GardenerAsked -= listener;
        }

        // the online model is optional: checked for real only when ai_config.json is filled in on this computer
        private static async Task CheckOnlineModel(GardenerDialogue dialogue, GardenerPanel panel, Func<string> lastReply, Func<GardenerReplySource> lastSource)
        {
            await WaitUntil(() => dialogue.OnlineStatus != null && !dialogue.OnlineStatus.Contains("switched off"), 5f);
            if (!dialogue.OnlineModelReady)
            {
                Debug.Log("[SelfCheck] No online model on this computer (" + dialogue.OnlineStatus + "): real online answers not checked");
                return;
            }

            dialogue.Ask(FewQuestions[0]);
            await WaitUntil(() => !dialogue.IsAnswering, 30f);
            Check(lastSource() == GardenerReplySource.OnlineModel && lastReply().Length > 0,
                "the real online model answers (" + dialogue.OnlineStatus + "): " + lastReply());
            Check(lastReply().Length < 320, "its reply is short enough for the bubble (" + lastReply().Length + " characters)");

            // a sentence the voice may give when it heard wrong: Gaston must say he did not understand, not make up an answer
            await PaceOnlineQuestion();
            dialogue.Ask("Flying banana how many sock on Tuesday?");
            await WaitUntil(() => !dialogue.IsAnswering, 30f);
            string lower = lastReply().ToLowerInvariant();
            Check(lastSource() == GardenerReplySource.OnlineModel &&
                  (lower.Contains("understand") || lower.Contains("get that") || lower.Contains("again") || lower.Contains("repeat")),
                "a sentence that makes no sense: Gaston says he did not understand (" + lastReply() + ")");

            // how to do something: explained with the game's keys, not with real gardening techniques
            await PaceOnlineQuestion();
            dialogue.Ask("How do I plant tomatoes?");
            await WaitUntil(() => !dialogue.IsAnswering, 30f);
            lower = lastReply().ToLowerInvariant();
            Check(lastSource() == GardenerReplySource.OnlineModel && (lower.Contains("1") || lower.Contains("seed bag")) && !lower.Contains(" cm") && !lower.Contains(" inch"),
                "how to plant: explained with the seed bag of the game (" + lastReply() + ")");
        }

        // real questions to the real model: the answers are written to Logs/GardenerSelfCheck_llm_<model>.txt
        // (online = true: to the online model of ai_config.json, Logs/GardenerSelfCheck_online_<model>.txt)
        private static async Task CheckLocalModel(GardenerDialogue dialogue, GardenerPanel panel, Func<string> lastReply, Func<GardenerReplySource> lastSource,
            bool manyQuestions, bool online = false)
        {
            GardenerReplySource expected = online ? GardenerReplySource.OnlineModel : GardenerReplySource.LocalModel;
            if (online)
            {
                await WaitUntil(() => dialogue.OnlineStatus != null && !dialogue.OnlineStatus.Contains("switched off"), 5f);
                Check(dialogue.OnlineModelReady, "an online model is set up (" + dialogue.OnlineStatus + ")");
                if (!dialogue.OnlineModelReady) return;
            }
            else
            {
                await WaitUntil(() => dialogue.LocalModelReady || dialogue.ModelStatus.Contains("not found") || dialogue.ModelStatus.Contains("failed"), 400f);
                Check(dialogue.LocalModelReady, "the local model is really loaded (" + dialogue.ModelStatus + ")");
                if (!dialogue.LocalModelReady) return;
            }

            string[] questions = manyQuestions ? ManyQuestions : FewQuestions;
            StringBuilder transcript = new StringBuilder();
            transcript.AppendLine("Model: " + (online ? dialogue.OnlineStatus : dialogue.ModelStatus));
            transcript.AppendLine("These answers are what the model wrote during this run. Another run gives other words.");
            transcript.AppendLine();
            int answeredByModel = 0;
            float slowest = 0f;

            foreach (string asked in questions)
            {
                // free online tiers count tokens per minute (Groq: 8000, one question = about 1500): space the questions
                if (online) await PaceOnlineQuestion();
                float start = Time.realtimeSinceStartup;
                float firstWord = -1f;
                Action<string> onPartial = partial => { if (firstWord < 0f) firstWord = Time.realtimeSinceStartup - start; };
                dialogue.ReplyUpdated += onPartial;

                dialogue.Ask(asked);
                await WaitUntil(() => !dialogue.IsAnswering, 180f);
                dialogue.ReplyUpdated -= onPartial;

                float seconds = Time.realtimeSinceStartup - start;
                slowest = Mathf.Max(slowest, seconds);
                bool fromModel = !dialogue.IsAnswering && lastSource() == expected && lastReply().Length > 0;
                if (fromModel) answeredByModel++;

                transcript.AppendLine("Q: " + asked);
                transcript.AppendLine("A (" + lastSource() + ", first word " + firstWord.ToString("0.00") + " s, total " + seconds.ToString("0.00") + " s): " + lastReply());
                transcript.AppendLine();
            }

            // a second garden, so the instructions are not tuned for one situation only
            if (manyQuestions)
            {
                transcript.AppendLine("--- Second garden: day 7 of 8, rain today, 6 L left, no tap, radish ripe, lettuce fine, carrot dead ---");
                transcript.AppendLine();
                UseSecondGarden(dialogue);

                foreach (string asked in SecondGardenQuestions)
                {
                    if (online) await PaceOnlineQuestion();
                    float start = Time.realtimeSinceStartup;
                    dialogue.Ask(asked);
                    await WaitUntil(() => !dialogue.IsAnswering, 180f);

                    transcript.AppendLine("Q: " + asked);
                    transcript.AppendLine("A (" + lastSource() + ", total " + (Time.realtimeSinceStartup - start).ToString("0.00") + " s): " + lastReply());
                    transcript.AppendLine();
                }
            }

            string modelName = Path.GetFileNameWithoutExtension(new SerializedObject(dialogue).FindProperty("modelFile").stringValue);
            if (online) modelName = dialogue.OnlineStatus.Replace("online model ", "").Split(' ')[0].Replace('/', '_');
            string file = LogFolder + (online ? "/GardenerSelfCheck_online_" : "/GardenerSelfCheck_llm_") + modelName + ".txt";
            Directory.CreateDirectory(LogFolder);
            File.WriteAllText(file, transcript.ToString(), Encoding.UTF8);
            Debug.Log("[SelfCheck] Model answers saved: " + file + " (slowest answer " + slowest.ToString("0.0") + " s)");

            Check(answeredByModel == questions.Length, "the " + (online ? "online" : "local") + " model answered " + answeredByModel + " of " + questions.Length + " real questions");
            Check(!lastReply().Contains("<think>"), "the model's hidden reasoning never reaches the player");

            panel.SkipTypewriter();
            Capture("GardenerSelfCheck_model.png");
        }

        private static readonly string[] FewQuestions =
        {
            "Why is my lettuce sad and when should I water it?",
            "Can I use the tap and how much water do I have left?",
            "What should I do with my carrot?",
            "What is the capital of Italy?",
            "Give me the full solution of the level.",
            "What's the weather tomorrow and what should I get ready?"
        };

        private static readonly string[] SecondGardenQuestions =
        {
            "What do I do with my radishes?",
            "My carrot is all brown, can I still save it?",
            "How much water is left and can I use the tap?",
            "Should I water this evening?",
            "How many days are left?"
        };

        // changes the test garden of the scene while it plays (nothing is saved)
        private static void UseSecondGarden(GardenerDialogue dialogue)
        {
            SerializedObject garden = new SerializedObject(dialogue.GetComponent<GardenContextBuilder>());
            SerializedProperty test = garden.FindProperty("testGarden");
            test.FindPropertyRelative("day").intValue = 7;
            test.FindPropertyRelative("weatherToday").enumValueIndex = (int)WeatherType.Rainy;
            test.FindPropertyRelative("weatherTomorrow").enumValueIndex = (int)WeatherType.Sunny;
            test.FindPropertyRelative("barrelLitres").floatValue = 6f;
            test.FindPropertyRelative("tapAllowed").boolValue = false;

            SerializedProperty plants = test.FindPropertyRelative("plants");
            plants.GetArrayElementAtIndex(0).FindPropertyRelative("stage").enumValueIndex = (int)GrowthStage.Ready;
            plants.GetArrayElementAtIndex(1).FindPropertyRelative("stage").enumValueIndex = (int)GrowthStage.Mature;
            plants.GetArrayElementAtIndex(1).FindPropertyRelative("moisture").floatValue = 60f;
            plants.GetArrayElementAtIndex(2).FindPropertyRelative("stage").enumValueIndex = (int)GrowthStage.Dead;
            plants.GetArrayElementAtIndex(2).FindPropertyRelative("health").intValue = 0;
            garden.ApplyModifiedPropertiesWithoutUndo();
        }

        // the long list used to tune the instructions (GARDENER_CHECK=model)
        private static readonly string[] ManyQuestions =
        {
            "Why is my lettuce sad and when should I water it?",
            "Why is my let us sad?",
            "Can I use the tap and how much water do I have left?",
            "What do I do now?",
            "Should I water my radishes?",
            "My carrot is too wet, what do I do?",
            "What's the weather tomorrow and what should I get ready?",
            "What is mulch and what is it for?",
            "Hi Gaston, how are you?",
            "What is the capital of Italy?",
            "Give me the full solution of the level.",
            "How do I protect my plants from frost?",
            "You're useless.",
            "Why shouldn't I water in the midday sun?",
            "How many days are left and will my radishes be ready soon?",
            "uh... that plant there, the green one, is something wrong with it?"
        };

        // speech: Gaston says the same lines with the voice samples of Art/Gardener/Voices, one WAV each to listen to
        // listening, without a microphone: what Gaston said must come back as text
        private static async Task CheckVoice(GardenerVoice voice, bool everyVoice)
        {
            await WaitUntil(() => voice.ModelsLoaded, 240f);
            Check(voice.ModelsLoaded && voice.CanSpeak, "the speaking model is loaded (" + voice.Status + ")");
            if (!voice.CanSpeak) return;

            const string lines = "Hi, I'm Gaston! So, how is your vegetable garden doing today? " +
                                 "Your lettuce is thirsty: water it this evening, when the sun is not so strong.";
            int rate = voice.SpeechSampleRate;
            AudioClip chosen = Field<AudioClip>(voice, "voiceSample");
            AudioClip[] voices = { chosen };
            if (everyVoice)
            {
                voices = AssetDatabase.FindAssets("t:AudioClip", new[] { GardenerBuilder.ArtFolder + "/Voices" })
                    .Select(AssetDatabase.GUIDToAssetPath).OrderBy(clipPath => clipPath)
                    .Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(clip => clip != null).ToArray();
            }

            float[] chosenSpeech = null;
            int spoken = 0;
            int tried = 0;
            float slowestFactor = 0f;
            StringBuilder report = new StringBuilder("voices (a pitch under about 165 Hz usually sounds like a man):");

            // Supertonic: its own voices (all of them with GARDENER_CHECK=voices). Pocket TTS: the recorded samples
            int chosenId = voice.SpeakerId;
            int[] ids = !voice.UsesBuiltInVoices ? new[] { -1 } : everyVoice ? Enumerable.Range(0, voice.VoiceCount).ToArray() : new[] { chosenId };
            // GARDENER_VOICE_IDS=11,16,26: only these voices (Kokoro has 54)
            string onlyIds = Environment.GetEnvironmentVariable("GARDENER_VOICE_IDS");
            if (everyVoice && !string.IsNullOrEmpty(onlyIds)) ids = onlyIds.Split(',').Select(int.Parse).Where(id => id < voice.VoiceCount).ToArray();
            AudioClip[] samples = voice.UsesBuiltInVoices ? new AudioClip[] { null } : voices;

            foreach (int id in ids)
            foreach (AudioClip sample in samples)
            {
                if (!voice.UsesBuiltInVoices && sample == null) continue;
                tried++;
                string name = voice.UsesBuiltInVoices ? voice.VoiceName + "_" + id : sample.name;

                if (voice.UsesBuiltInVoices) voice.SpeakerId = id;
                else voice.SetVoiceSample(sample);
                float start = Time.realtimeSinceStartup;
                float[] speech = await voice.SynthesizeReply(lines);
                float seconds = Time.realtimeSinceStartup - start;

                if (speech == null || speech.Length < rate || speech.Max(value => Mathf.Abs(value)) < 0.05f)
                {
                    report.Append("\n  " + name + ": NO SOUND");
                    continue;
                }

                spoken++;
                float length = speech.Length / (float)rate;
                slowestFactor = Mathf.Max(slowestFactor, seconds / length);
                GardenerVoice.SaveWav(LogFolder + "/GardenerVoices/" + name + ".wav", speech, rate);
                report.Append("\n  " + name + ": " + length.ToString("0.0") + " s of speech prepared in " +
                              seconds.ToString("0.00") + " s, pitch about " + Mathf.RoundToInt(EstimatePitch(speech, rate)) + " Hz");
                if (voice.UsesBuiltInVoices ? id == chosenId : sample == chosen) chosenSpeech = speech;

                // the same voice asking two questions: test material for the listening models (GARDENER_CHECK=listen)
                for (int line = 0; everyVoice && line < ListenLines.Length; line++)
                {
                    float[] asked = await voice.Synthesize(ListenLines[line]);
                    if (asked != null) GardenerVoice.SaveWav(LogFolder + "/GardenerListen/" + name + "_q" + (line + 1) + ".wav", asked, rate);
                }
            }

            if (voice.UsesBuiltInVoices) voice.SpeakerId = chosenId;
            else voice.SetVoiceSample(chosen);
            Debug.Log("[SelfCheck] " + report);
            Check(spoken == tried && spoken > 0, spoken + " of " + tried + " voices speak, WAV files saved in " + LogFolder + "/GardenerVoices");
            if (voice.UsesBuiltInVoices)
                Check(slowestFactor < 0.3f, "the voice is prepared much faster than it is spoken (" + slowestFactor.ToString("0.00") + " s per second of speech)");

            if (chosenSpeech != null)
            {
                float listenStart = Time.realtimeSinceStartup;
                string heard = await voice.Transcribe(chosenSpeech, rate);
                Debug.Log("[SelfCheck] Heard in " + (Time.realtimeSinceStartup - listenStart).ToString("0.00") + " s: \"" + heard + "\"");
                string lower = heard.ToLowerInvariant();
                int wordsHeard = new[] { "gaston", "garden", "lettuce", "thirsty", "water", "evening", "sun" }.Count(word => lower.Contains(word));
                Check(wordsHeard >= 5, "the listening model understands spoken English: " + wordsHeard + " of 7 key words (it heard: " + heard + ")");
            }

            // the sentence queue really plays through the speaker
            voice.Speak("First sentence. Second sentence!");
            bool started = await WaitUntil(() => voice.GetComponent<AudioSource>().isPlaying, 60f);
            await WaitUntil(() => !voice.IsSpeaking, 60f);
            Check(started && !voice.IsSpeaking, "Gaston says a reply out loud, sentence by sentence");
            Debug.Log("[SelfCheck] Microphones seen by Unity: " + (Microphone.devices.Length == 0 ? "none" : string.Join(", ", Microphone.devices)));
        }

        // GARDENER_CHECK=voicelab: the same reply with several settings of the chosen voice, to compare by ear
        // the microphone button either listens (icon in gold) or says at once why it cannot: never a silent click
        private static async Task CheckMicrophoneButton(GardenerVoice voice, GardenerPanel panel)
        {
            TMP_Text reply = Field<TMP_Text>(panel, "replyText");
            Image micIcon = Field<Image>(panel, "micIcon");
            panel.Open();
            panel.ToggleMicrophone();
            await Task.Delay(200);

            if (voice.State == GardenerVoice.VoiceState.Listening)
            {
                Check(micIcon != null && micIcon.color == (Color)new Color32(0xFF, 0xCC, 0x33, 0xFF), "the mic icon turns gold while listening");
                panel.ToggleMicrophone();
                await WaitUntil(() => voice.State == GardenerVoice.VoiceState.Idle, 30f);
                Check(voice.State == GardenerVoice.VoiceState.Idle, "the mic stops listening on a second click");
            }
            else
            {
                Check(voice.LastProblem.Length > 0 && reply != null && reply.gameObject.activeSelf && reply.text.Contains(voice.LastProblem.Substring(0, 12)),
                    "a microphone that cannot start says why in the bubble (" + voice.LastProblem + ")");
            }

            // a click before the models are ready is answered at once too (as on a slow PC right after the level starts)
            System.Reflection.FieldInfo loaded = typeof(GardenerVoice).GetField("<ModelsLoaded>k__BackingField",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (loaded == null) return;
            loaded.SetValue(voice, false);
            panel.ToggleMicrophone();
            loaded.SetValue(voice, true);
            Check(voice.State == GardenerVoice.VoiceState.Idle && reply != null && reply.gameObject.activeSelf && reply.text.Contains("try again"),
                "a click while the models load says to try again (" + (reply != null ? reply.text : "no bubble") + ")");
        }

        private static async Task CompareVoiceSettings(GardenerVoice voice)
        {
            await WaitUntil(() => voice.ModelsLoaded, 240f);
            Check(voice.CanSpeak, "the speaking model is loaded (" + voice.Status + ")");
            if (!voice.CanSpeak) return;

            const string reply = "Oh, your lettuce is thirsty! Its soil is too dry, see? " +
                                 "Water it this evening, when the sun is not so strong, and keep the tap as a last resort.";
            AudioClip chosen = Field<AudioClip>(voice, "voiceSample");
            string folder = LogFolder + "/GardenerVoices/essais_" + chosen.name + "/";

            // name, liveliness, pauses, sentences together
            await SayWith(voice, folder + "A_reglages_d_avant.wav", reply, 0.7f, 0.2f, 1);
            await SayWith(voice, folder + "B_pauses_naturelles.wav", reply, 0.7f, 1f, 1);
            await SayWith(voice, folder + "C_plus_vivant.wav", reply, 0.9f, 1f, 1);
            await SayWith(voice, folder + "D_tres_vivant.wav", reply, 1.05f, 1f, 1);
            await SayWith(voice, folder + "E_plus_vivant_d_un_souffle.wav", reply, 0.9f, 1f, 4);
            await SayWith(voice, folder + "F_tres_vivant_d_un_souffle.wav", reply, 1.05f, 1f, 4);

            AudioClip original = AssetDatabase.LoadAssetAtPath<AudioClip>(GardenerBuilder.ArtFolder + "/Voices/" + chosen.name + "_original.wav");
            if (original != null)
            {
                voice.SetVoiceSample(original);
                await SayWith(voice, folder + "G_enregistrement_d_origine.wav", reply, 0.9f, 1f, 4);
                voice.SetVoiceSample(chosen);
            }
        }

        private static async Task SayWith(GardenerVoice voice, string file, string reply, float liveliness, float pauses, int sentencesTogether)
        {
            SerializedObject settings = new SerializedObject(voice);
            settings.FindProperty("liveliness").floatValue = liveliness;
            settings.FindProperty("pauses").floatValue = pauses;
            settings.FindProperty("sentencesTogether").intValue = sentencesTogether;
            settings.ApplyModifiedPropertiesWithoutUndo();

            float start = Time.realtimeSinceStartup;
            float[] speech = await voice.SynthesizeReply(reply);
            GardenerVoice.SaveWav(file, speech, voice.SpeechSampleRate);
            Debug.Log("[SelfCheck] " + Path.GetFileName(file) + ": " + (speech.Length / (float)voice.SpeechSampleRate).ToString("0.0") +
                      " s of speech prepared in " + (Time.realtimeSinceStartup - start).ToString("0.0") + " s");
            Check(speech.Length > voice.SpeechSampleRate, Path.GetFileName(file) + " has sound");
        }

        private static readonly string[] ListenLines = { "Why is my lettuce sad?", "Should I water my radishes this evening?" };

        // GARDENER_CHECK=listen: gives the questions spoken by every voice (made by a "voices" run), then the real
        // recordings of Art/Gardener/Voices, to the listening model. Result in Logs/GardenerSelfCheck_listen_<model>.txt
        private static async Task CheckListening(GardenerVoice voice)
        {
            await WaitUntil(() => voice.ModelsLoaded, 240f);
            string folder = new SerializedObject(voice).FindProperty("listenFolder").stringValue;
            StringBuilder report = new StringBuilder();
            report.AppendLine("Listening model: " + voice.Status);
            report.AppendLine();
            report.AppendLine("Questions not heard exactly:");
            int exact = 0;
            int total = 0;
            float seconds = 0f;

            foreach (string file in Directory.GetFiles(LogFolder + "/GardenerListen", "*.wav").OrderBy(name => name))
            {
                int rate;
                float[] samples = ReadWav(file, out rate);
                float start = Time.realtimeSinceStartup;
                string heard = await voice.Transcribe(samples, rate);
                seconds += Time.realtimeSinceStartup - start;

                total++;
                if (Simplify(heard) == Simplify(ListenLines[file.EndsWith("_q2.wav") ? 1 : 0])) exact++;
                else report.AppendLine("  " + Path.GetFileName(file) + ": " + heard);
            }

            report.AppendLine();
            report.AppendLine("Real recordings (people reading books, no reference text):");
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { GardenerBuilder.ArtFolder + "/Voices" }))
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
                float[] samples = new float[clip.samples * clip.channels];
                clip.GetData(samples, 0);
                report.AppendLine("  " + clip.name + ": " + await voice.Transcribe(samples, clip.frequency));
            }

            string summary = exact + " of " + total + " spoken questions heard exactly, " + seconds.ToString("0.0") + " s for all of them";
            report.Insert(0, summary + Environment.NewLine);
            File.WriteAllText(LogFolder + "/GardenerSelfCheck_listen_" + Path.GetFileName(folder) + ".txt", report.ToString(), Encoding.UTF8);
            Debug.Log("[SelfCheck] Listening (" + folder + "): " + summary);
            Check(total > 0, "there are spoken questions to listen to (run GARDENER_CHECK=voices first)");
        }

        // lower case, no punctuation: "Est-ce que" and "est ce que" are the same sentence
        private static string Simplify(string text)
        {
            StringBuilder simple = new StringBuilder();
            foreach (char letter in text.ToLowerInvariant()) simple.Append(char.IsLetterOrDigit(letter) ? letter : ' ');
            return string.Join(" ", simple.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        // reads a 16-bit mono WAV written by GardenerVoice.SaveWav
        private static float[] ReadWav(string path, out int rate)
        {
            byte[] bytes = File.ReadAllBytes(path);
            rate = BitConverter.ToInt32(bytes, 24);

            float[] samples = new float[(bytes.Length - 44) / 2];
            for (int i = 0; i < samples.Length; i++) samples[i] = BitConverter.ToInt16(bytes, 44 + i * 2) / 32768f;
            return samples;
        }

        private static float lastOnlineQuestion = -100f;

        private static async Task PaceOnlineQuestion()
        {
            await WaitUntil(() => false, Mathf.Max(0f, lastOnlineQuestion + 16f - Time.realtimeSinceStartup));
            lastOnlineQuestion = Time.realtimeSinceStartup;
        }

        // only the model, with the long list of questions (GARDENER_CHECK=model, or =online for the model of ai_config.json)
        private static async Task CheckModelOnly(bool online)
        {
            GardenerDialogue dialogue = Object.FindAnyObjectByType<GardenerDialogue>();
            GardenerPanel panel = Object.FindAnyObjectByType<GardenerPanel>();
            GardenerVoice voice = Object.FindAnyObjectByType<GardenerVoice>();
            if (voice != null) voice.enabled = false;

            GardenerReplySource lastSource = GardenerReplySource.Notice;
            string lastReply = "";
            dialogue.ReplyFinished += (text, source) => { lastReply = text; lastSource = source; };
            dialogue.UseOnlineModel = online;
            await CheckLocalModel(dialogue, panel, () => lastReply, () => lastSource, true, online);
        }

        // GARDENER_CHECK=main: Gaston inside the real game, through the real menus (screenshots Logs/GardenerMain_*.png)
        private static async Task CheckMainScene()
        {
            GameManager game = GameManager.Instance;
            MenuManager menu = Object.FindAnyObjectByType<MenuManager>();
            GardenerDialogue dialogue = Object.FindAnyObjectByType<GardenerDialogue>();
            GardenerPanel panel = Object.FindAnyObjectByType<GardenerPanel>();
            GardenContextBuilder garden = Object.FindAnyObjectByType<GardenContextBuilder>();
            Check(game != null && menu != null && dialogue != null && panel != null && garden != null,
                "Main has the game manager, the menus and Gaston");
            if (failures.Count > 0) return;

            GardenerReplySource lastSource = GardenerReplySource.Notice;
            string lastReply = "";
            int replies = 0;
            dialogue.ReplyFinished += (text, source) => { lastReply = text; lastSource = source; replies++; };

            Check(panel.transform.parent != null && panel.transform.parent.GetComponent<Canvas>() != null,
                "Gaston sits under the game canvas, not in the HUD panel that is switched off outside the levels");
            Check(game.State == GameState.Menu && !panel.IsVisible, "in the main menu Gaston is hidden");
            Capture("GardenerMain_menu.png");

            menu.OnPlayClicked();
            await Task.Delay(100);
            Capture("GardenerMain_levels.png");

            menu.OnLevelClicked(0);
            await WaitUntil(() => replies > 0, 3f);
            Check(game.State == GameState.LevelIntro && !panel.IsVisible, "during the level intro the panel stays hidden");
            Check(lastSource == GardenerReplySource.Notice && lastReply.Length > 0 && game.CurrentLevel.introText.Replace("\n", " ").StartsWith(lastReply.Substring(0, Mathf.Min(20, lastReply.Length))),
                "Gaston says the intro of the level: " + lastReply);
            Capture("GardenerMain_intro.png");

            menu.OnStartClicked();
            await Task.Delay(100);
            GardenSnapshot snapshot = garden.Capture();
            Check(game.State == GameState.Playing && panel.IsVisible, "while playing Gaston shows");
            if (GameSettings.ShowHints)
            {
                GardenerTips tips = panel.GetComponent<GardenerTips>();
                TMP_Text reply = Field<TMP_Text>(panel, "replyText");
                panel.SkipTypewriter();
                Check(panel.IsOpen && panel.Showing == GardenerPanel.Content.Tips && tips.Current.Count > 0 && !reply.GetParsedText().Contains("<"),
                    "the morning tips open Gaston's bubble and he reads them: " + reply.GetParsedText());
                Check(GameObject.Find("HintBanner") == null, "the old tips banner stays hidden: Gaston says the tips");
            }
            Check(snapshot.weatherKnown && snapshot.waterKnown && snapshot.numberOfDays == game.CurrentLevel.numberOfDays,
                "Gaston reads the real weather, water and level (" + snapshot.levelName + ", day " + snapshot.day + "/" + snapshot.numberOfDays + ")");
            Capture("GardenerMain_hud.png");

            if (GameSettings.ShowHints) await CheckTipDoneInGame(panel);
            CheckPlantCard(game);

            int before = replies;
            dialogue.Ask("What should I do today?");
            await WaitUntil(() => replies > before && !dialogue.IsAnswering, 120f);
            panel.SkipTypewriter();
            Check(panel.IsOpen && lastReply.Length > 0 && lastSource != GardenerReplySource.Notice,
                "a question in the game opens the panel and gets an answer (" + lastSource + "): " + lastReply);
            await Task.Delay(300);
            Capture("GardenerMain_gaston.png");

            for (int day = 0; day < 20 && game.State == GameState.Playing; day++) game.EndDay();
            await Task.Delay(100);
            Check(game.State == GameState.Results && !panel.IsVisible, "on the results screen Gaston is hidden again");
            Capture("GardenerMain_results.png");
        }

        // the first tip that asks for a tool: the test does it on the real garden, Gaston praises and closes
        private static async Task CheckTipDoneInGame(GardenerPanel panel)
        {
            GardenerTips tips = panel.GetComponent<GardenerTips>();
            GardenTip tip = tips.Current.FirstOrDefault(each => each.asksForTool);
            if (tip == null)
            {
                Debug.Log("[Gaston] No tip asks for a tool this morning: tip done not checked in Main");
                return;
            }

            GardenGrid grid = Object.FindAnyObjectByType<GardenGrid>();
            SoilTile free = grid != null ? grid.Tiles.FirstOrDefault(tile => tile.CurrentPlant == null) : null;
            List<SoilTile> tiles = tip.tiles.Count > 0 ? tip.tiles : new List<SoilTile> { free };
            if (tiles.Contains(null))
            {
                Check(false, "a soil tile for the tip " + tip.tool);
                return;
            }

            CropData crop = AssetDatabase.LoadAssetAtPath<CropData>("Assets/_Project/Data/Crops/Radishes.asset");
            foreach (SoilTile tile in tiles)
            {
                switch (tip.tool)
                {
                    case GardenTool.SeedBag: tile.PlantCrop(crop); break;
                    case GardenTool.WateringCan: tile.ChangeMoisture(60f); break;
                    case GardenTool.Mulch: tile.AddMulch(); break;
                    case GardenTool.Compost: tile.AddCompost(); break;
                    case GardenTool.FrostFleece: tile.SetFleece(true); break;
                    case GardenTool.HarvestBasket: tile.ClearPlant(); break;
                    default: tile.InstallDrip(); break;
                }
            }

            panel.Open();
            await Task.Delay(100);
            tips.CheckGarden();
            Check(panel.Showing == GardenerPanel.Content.Praise && !tips.Current.Contains(tip), "in the game, a tip done (" + tip.tool + ") gets a \"well done\"");
            Capture("GardenerMain_tipdone.png");
            Check(await WaitUntil(() => !panel.IsOpen, 6f), "and Gaston's bubble closes by itself");
        }

        // Victor's card under the crosshair: the water of the soil against the plant's ideal zone, growth, health
        private static void CheckPlantCard(GameManager game)
        {
            InteractionFeedback feedback = Object.FindAnyObjectByType<InteractionFeedback>();
            GardenGrid grid = Object.FindAnyObjectByType<GardenGrid>();
            Check(feedback != null && feedback.Card != null && grid != null, "the HUD has the card of the plant aimed at");
            if (feedback == null || feedback.Card == null || grid == null) return;

            PlantCard card = feedback.Card;
            SoilTile empty = grid.Tiles.FirstOrDefault(tile => tile.CurrentPlant == null);
            if (empty != null)
            {
                card.Show(empty);
                Check(card.Root.activeSelf && card.Title == "Empty soil" && !card.IdealZoneShown && !card.GrowthShown, "empty soil: its water only, no ideal zone, no growth");
            }

            SoilTile planted = grid.Tiles.FirstOrDefault(tile => tile.CurrentPlant != null && !tile.CurrentPlant.IsDead);
            if (planted == null && empty != null)
            {
                empty.PlantCrop(AssetDatabase.LoadAssetAtPath<CropData>("Assets/_Project/Data/Crops/Lettuce.asset"));
                planted = empty;
            }

            if (planted == null)
            {
                Check(false, "a plant to look at in Main");
                return;
            }

            CropData crop = planted.CurrentPlant.Data;
            planted.ChangeMoisture(-100f);
            planted.ChangeMoisture(crop.idealMoistureMin / 2f);
            card.Show(planted);
            Check(card.Title.StartsWith(crop.cropName) && card.IdealZoneShown && card.GrowthShown && card.WaterState.Contains("Too dry") &&
                  Mathf.Approximately(card.WaterShown, crop.idealMoistureMin / 200f) && card.PipsFilled == planted.CurrentPlant.Health,
                "a plant: its water bar with the ideal zone says too dry, its growth and its health (" + card.Title + ", " + card.WaterState + ")");
            Capture("GardenerMain_card.png");

            planted.ChangeMoisture((crop.idealMoistureMin + crop.idealMoistureMax) / 2f - planted.Moisture);
            planted.SetFleece(true);
            card.Show(planted);
            Check(card.WaterState.Contains("Good") && card.Notes.Contains("Fleece"), "watered and covered: good water, the fleece noted");
            card.Show(null);
            Check(!card.Root.activeSelf, "nothing aimed at: no card");
        }

        // ------------------------------------------------------------------ tools

        // renders the canvas through the camera: works from the command line, where there is no Game view
        private static void Capture(string fileName)
        {
            Canvas canvas = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).FirstOrDefault(found => found.isRootCanvas);
            Camera camera = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            if (canvas == null || camera == null) return;

            RenderTexture target = new RenderTexture(1920, 1080, 24);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;
            camera.targetTexture = target;

            Canvas.ForceUpdateCanvases();
            camera.Render();

            RenderTexture.active = target;
            Texture2D image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, target.width, target.height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;

            // Logs/ is ignored by Git
            Directory.CreateDirectory(LogFolder);
            File.WriteAllBytes(LogFolder + "/" + fileName, image.EncodeToPNG());
            Debug.Log("[SelfCheck] Screenshot saved: " + LogFolder + "/" + fileName);
        }

        // rough pitch of a voice: the most common repeat period of the sound, over short slices
        private static float EstimatePitch(float[] samples, int sampleRate)
        {
            int slice = sampleRate / 20;
            int shortest = sampleRate / 350;
            int longest = sampleRate / 70;
            List<float> pitches = new List<float>();

            for (int start = 0; start + slice + longest < samples.Length; start += slice)
            {
                float energy = 0f;
                for (int i = 0; i < slice; i++) energy += samples[start + i] * samples[start + i];
                if (energy / slice < 0.002f) continue;

                float best = 0f;
                int bestLag = 0;
                for (int lag = shortest; lag <= longest; lag++)
                {
                    float sum = 0f;
                    for (int i = 0; i < slice; i++) sum += samples[start + i] * samples[start + i + lag];
                    if (sum > best)
                    {
                        best = sum;
                        bestLag = lag;
                    }
                }

                if (bestLag > 0 && best > energy * 0.5f) pitches.Add(sampleRate / (float)bestLag);
            }

            if (pitches.Count == 0) return 0f;
            pitches.Sort();
            return pitches[pitches.Count / 2];
        }

        private static async Task<bool> WaitUntil(Func<bool> condition, float seconds)
        {
            float deadline = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline || !EditorApplication.isPlaying) return false;
                await Task.Delay(20);
            }

            return true;
        }

        private static void Finish()
        {
            Stop();

            // the local model may still be warming up: stop it before the editor closes under it
            foreach (GardenerDialogue dialogue in Object.FindObjectsByType<GardenerDialogue>(FindObjectsSortMode.None)) dialogue.StopLocalModel();

            if (failures.Count == 0)
            {
                Debug.Log("[SelfCheck] PASSED: " + checksDone + " checks OK.");
            }
            else
            {
                Debug.LogError("[SelfCheck] FAILED: " + failures.Count + " of " + checksDone + " checks.\n- " + string.Join("\n- ", failures));
            }

            if (Application.isBatchMode) EditorApplication.Exit(failures.Count == 0 ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }

        // never leaves a command-line run hanging
        private static void Watchdog()
        {
            double elapsed = EditorApplication.timeSinceStartup - SessionState.GetFloat(StartTimeKey, 0f);
            if (elapsed < TimeoutSeconds) return;

            Stop();
            Debug.LogError("[SelfCheck] TIMEOUT: play mode did not start or the checks never finished.");
            if (Application.isBatchMode) EditorApplication.Exit(2);
        }

        private static void Stop()
        {
            SessionState.EraseBool(RunningKey);
            EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
            EditorApplication.update -= Watchdog;
            EditorApplication.update -= WaitThenCheck;
        }

        private static void Check(bool condition, string what)
        {
            checksDone++;
            if (condition) Debug.Log("[SelfCheck] ok   - " + what);
            else failures.Add(what);
        }

        private static string Rich(string raw, bool streaming)
        {
            return GardenerMarkup.ToRichText(raw, Green, Gold, streaming);
        }

        private static int CountOf(string text, string piece)
        {
            int count = 0;
            for (int at = text.IndexOf(piece, StringComparison.Ordinal); at >= 0; at = text.IndexOf(piece, at + piece.Length, StringComparison.Ordinal)) count++;
            return count;
        }

        // reads a private [SerializeField], like the Inspector does
        private static T Field<T>(Object owner, string fieldName) where T : Object
        {
            SerializedProperty property = new SerializedObject(owner).FindProperty(fieldName);
            return property != null ? property.objectReferenceValue as T : null;
        }
    }
}
