using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using LLMUnity;
using UnityEngine;
using UnityEngine.Networking;

namespace GardenWise
{
    // where a reply comes from: the UI says when the online AI is missing, and when no AI could answer at all
    public enum GardenerReplySource
    {
        LocalModel,
        Unavailable, // no AI could answer: Gaston says so, he never makes up a pre-written answer
        Notice,
        OnlineModel
    }

    // owner 5 - the single entry point to talk to Gaston, whatever the input (keyboard, voice...)
    // each question is independent: fresh garden context, no history, no limit
    // the answer comes, in this order, from an online model (only when ai_config.json is filled in and the internet works),
    // the local model (LLMUnity, no server, no key); when neither can answer, Gaston says so (no pre-written answers)
    [DefaultExecutionOrder(-10)] // Awake must run before LLMUnity's components, see Awake
    public class GardenerDialogue : MonoBehaviour
    {
        [Header("Garden")]
        [SerializeField] private GardenContextBuilder garden;

        [Header("Local model")]
        [SerializeField] private bool useLocalModel = true;
        [SerializeField] private LLM llm;
        [SerializeField] private LLMAgent agent;
        [Tooltip("GGUF file. Looked for in LLMUnity's models folder (LLMUnitySetup.modelDownloadPath: AppData/Roaming/LLMUnity/models on Windows, ~/.config/LLMUnity/models on macOS), then in StreamingAssets.")]
        [SerializeField] private string modelFile = "gemma-3-4b-it-Q4_K_M.gguf";

        [Header("Online model (first choice when its file is filled in)")]
        [SerializeField] private bool useOnlineModel = true;
        [Tooltip("File in StreamingAssets, never in Git: apiUrl, apiKey, model of any OpenAI-compatible service (Groq...). " +
                 "Copy ai_config.example.json. Missing or not filled in: Gaston uses the local model.")]
        [SerializeField] private string onlineConfigFile = "ai_config.json";
        [Tooltip("Seconds to wait for the online model before the local model answers instead.")]
        [SerializeField] private float onlineTimeout = 8f;
        [Tooltip("After a refusal (wrong key, quota reached), the online model is left aside for at most this long " +
                 "(less when the service says when to try again).")]
        [SerializeField] private float onlinePause = 120f;

        // rules, what the game lets the player do, and a few examples of style: the model answers freely from the garden state
        // (a small model follows examples much better than rules alone)
        [TextArea(10, 30)]
        [SerializeField] private string instructions =
            "You are Gaston, the master gardener of the educational game GardenWise. You talk to a beginner player, often a student aged 11 to 14. " +
            "The player speaks out loud: the question comes through speech recognition.\n" +
            "Your character: friendly, warm, enthusiastic, a little funny, never mocking.\n" +
            "\n" +
            "How to answer:\n" +
            "- Always answer in English.\n" +
            "- 1 or 2 short sentences, 35 words at most, with simple words. Never more: your answer must fit in a small speech bubble.\n" +
            "- Talk directly to the player: never tell a story, never talk about yourself in the third person.\n" +
            "- First answer exactly what the player asks. If the question has several parts, answer each one.\n" +
            "- When the player asks for a number (water, days, health), give the exact number from the garden state.\n" +
            "- Rely on the garden state given with the question and never say anything that contradicts it. " +
            "The \"To do\" advice of each plant is always right: do not invent another explanation.\n" +
            "- Each line of the garden state is one single plant: talk about it in the singular (your lettuce, your carrot).\n" +
            "- To name a key, take it from the Controls line of the garden state: the player can change the keys.\n" +
            "- Give a hint or the next good action, never the full solution of the level.\n" +
            "- You only talk about gardening, plants, seasons, weather and saving water. " +
            "For any other topic, say so kindly without answering it and come back to the garden.\n" +
            "\n" +
            "When you do not understand:\n" +
            "- Speech recognition sometimes changes words that sound alike (\"let us\" for \"lettuce\", \"tomb a toe\" for \"tomato\"): " +
            "fix them only when the meaning is obvious from the plants of the garden.\n" +
            "- If the sentence makes no sense, is cut off, or could mean several things: do not guess and do not make up an answer. " +
            "Say you did not quite understand, repeat in a few words what you heard, and ask the player to say it again.\n" +
            "\n" +
            "What the player can do in the game (explain with these actions, not with real gardener techniques like depth or spacing):\n" +
            "- Walk, look around with the mouse, and use the tool in hand with a click on a soil tile.\n" +
            "- Seed bag: plants on an empty soil tile; its key pressed again picks the next seed. " +
            "Watering can: waters a tile; its key pressed again switches between the rain barrel and the tap.\n" +
            "- Mulch: the soil dries half as fast. Harvest basket: picks a ripe plant, or clears a dead one.\n" +
            "- Compost: the plant grows faster and feels better. Frost fleece: covers a tile so frost does not hurt the plant at night, " +
            "used again it comes off. Drip kit: every night it tops up the tile from the rain barrel, with no waste. " +
            "Compost, fleeces and drip kits are limited in each level.\n" +
            "- Ringing the bell ends the day: the night passes, the plants grow or lose health.\n" +
            "- The garden guide shows every crop of the level; the tips key gives today's tips again.\n" +
            "\n" +
            "What you know about the garden:\n" +
            "- Soil too dry: water it, ideally in the evening or early in the morning, when less water evaporates.\n" +
            "- Soil too wet: stop watering and wait for it to dry. Never mulch in that case.\n" +
            "- Mulch keeps the water in the soil: it helps on soil that dries too fast, before sun or a heat wave.\n" +
            "- Take water from the rain barrel first. The tap is the last resort: it costs water-saving points.\n" +
            "- If it rains tomorrow, there is no need to water much today.\n" +
            "- A badly watered plant loses health every night.\n" +
            "- Each crop grows at full speed in its own season and the next one, slowly out of season. " +
            "In winter only frost-hardy crops grow, slowly.\n" +
            "- A frost night hurts tender crops (tomato, basil, zucchini...) unless a frost fleece covers them.\n" +
            "- Companion planting: a crop next to a friend (on a neighbouring tile, not diagonal) grows 25% faster.\n" +
            "\n" +
            "Formatting: highlight 1 to 3 keywords, [green]word[/green] for a plant name or a good action, " +
            "[gold]word[/gold] for a danger or a number. Never on a small word like \"it\", \"rest\" or \"water\". " +
            "Always close the marker. No other formatting, no emoji, no list.\n" +
            "\n" +
            "Examples of your style (the garden of these examples is not the player's: take the tone, do not copy the sentences):\n" +
            "Player: Why are my tomato leaves drooping and should I water it?\n" +
            "Gaston: Your [green]tomato[/green] is thirsty, its soil is [gold]too dry[/gold]! Grab the watering can with key 2 and give it a drink this evening.\n" +
            "Player: How do I plant carrots?\n" +
            "Gaston: Take the [green]seed bag[/green] with key 1, aim at an empty soil tile and click. Don't forget to water it afterwards!\n" +
            "Player: Is the lawnmower blue tomorrow?\n" +
            "Gaston: Oops, I didn't quite get that, I heard \"the lawnmower blue tomorrow\". Can you ask me again?\n" +
            "Player: Do you know a good movie?\n" +
            "Gaston: Ha, my cinema is the vegetable patch! Tell me instead how your [green]plants[/green] are doing today.\n" +
            "Player: Give me the solution of the level.\n" +
            "Gaston: No cheating, you learn by gardening! A hint: look for the [green]plant[/green] whose soil is the [gold]driest[/gold].\n" +
            "Player: There is frost tonight, what do I do?\n" +
            "Gaston: Cover your [green]basil[/green] with a [green]frost fleece[/green] (key 6) before night, or the [gold]frost[/gold] will hurt it!";

        [Tooltip("Local model: at most this many tokens (about 3 characters each) per reply.")]
        [SerializeField] private int localWords = 160;

        [Tooltip("The reply is cut after this many sentences, whatever the model writes.")]
        [SerializeField] private int maxSentences = 3;

        [Header("Settings")]
        [Tooltip("When a level starts, Gaston says its intro text (LevelData.introText), with his voice, without the model.")]
        [SerializeField] private bool readLevelIntro = true;
        [Tooltip("The tips of the day (UI/GardenHints, every morning and on the tips key) open his bubble and he reads them out.")]
        [SerializeField] private bool readTips = true;
        [SerializeField] private bool logToConsole = true;

        // local events for Gaston's own UI and voice (the other systems only listen to GameEvents.GardenerAsked)
        public event Action<string> QuestionAsked;
        public event Action<string> ReplyUpdated;
        public event Action<string, GardenerReplySource> ReplyFinished;

        // the tips of the day are coming: the panel opens the bubble for them
        public event Action TipsGiven;

        // only for the self-check: stands in for the local model (message, onPartial, onDone)
        public Action<string, Action<string>, Action<string>> TestModel;

        // only for the self-check: stands in for the online model (message, onDone with null when it fails)
        public Action<string, Action<string>> TestOnline;

        // questions asked since the level started
        public int QuestionCount { get; private set; }
        public bool IsAnswering { get; private set; }

        // one line for the Console and the tests: is the model really loaded?
        public string ModelStatus { get; private set; }

        public bool UseLocalModel
        {
            get { return useLocalModel; }
            set { useLocalModel = value; }
        }

        public bool UseOnlineModel
        {
            get { return useOnlineModel; }
            set { useOnlineModel = value; }
        }

        // one line for the Console and the tests: is the online model set up?
        public string OnlineStatus { get; private set; }

        public bool OnlineModelReady
        {
            get
            {
                if (!useOnlineModel) return false;
                if (TestOnline != null) return true;
                return online != null && Time.realtimeSinceStartup >= onlinePausedUntil &&
                       Application.internetReachability != NetworkReachability.NotReachable;
            }
        }

        // ai_config.json is filled in on this computer (the service may still be unreachable or paused)
        public bool OnlineConfigured
        {
            get { return useOnlineModel && (online != null || TestOnline != null); }
        }

        public bool LocalModelReady
        {
            get
            {
                if (!useLocalModel) return false;
                if (TestModel != null) return true;
                return RealModelReady;
            }
        }

        // the real model, whatever the self-check plays
        private bool RealModelReady
        {
            get { return modelFound && warmedUp && llm != null && llm.started && !llm.failed && agent != null && agent.llmAgent != null; }
        }

        private bool modelFound;
        private bool warmUpStarted;
        private bool warmedUp;
        private bool readyLogged;
        private bool askedLocalModel;
        private Task localCall;
        private int requestId;
        private OnlineConfig online;
        private float onlinePausedUntil;
        private UnityWebRequest onlineRequest;

        // the content of ai_config.json
        [Serializable]
        private class OnlineConfig
        {
            public string apiUrl;
            public string apiKey;
            public string model;
            public string reasoningEffort; // optional, only for the models that think first (gpt-oss: "low")
        }

        [Serializable]
        private class OnlineResponse
        {
            public OnlineChoice[] choices;
            public OnlineError error;
        }

        [Serializable]
        private class OnlineChoice
        {
            public OnlineMessage message;
        }

        [Serializable]
        private class OnlineMessage
        {
            public string content;
        }

        [Serializable]
        private class OnlineError
        {
            public string message;
        }

        // runs before LLMUnity starts: give it the model file, or switch it off when the file is not on this PC
        private void Awake()
        {
            // these come before any object is destroyed, unlike OnApplicationQuit or OnDisable (see StopLocalModel)
            Application.quitting += StopLocalModel;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged += HandlePlayModeChanged;
#endif
            ModelStatus = "local model switched off";
            if (!useLocalModel || llm == null || agent == null) return;

            string path = FindModelFile();
            modelFound = path != null;

            if (!modelFound)
            {
                llm.gameObject.SetActive(false);
                ModelStatus = "model file " + modelFile + " not found, only the online model can answer";
                Debug.LogWarning("[Gaston] " + ModelStatus + ". Put it in " + LLMUnitySetup.modelDownloadPath);
                return;
            }

            llm.SetModel(path);
            agent.systemPrompt = instructions;
            ModelStatus = "loading " + modelFile;
        }

        private void Start()
        {
            OnlineStatus = "online model switched off";
            if (useOnlineModel) StartCoroutine(LoadOnlineConfig());
        }

        // on Android (Quest) StreamingAssets is inside the package: it can only be read with a web request
        private IEnumerator LoadOnlineConfig()
        {
            string path = Path.Combine(Application.streamingAssetsPath, onlineConfigFile);
            string json = null;

            if (path.Contains("://"))
            {
                using (UnityWebRequest request = UnityWebRequest.Get(path))
                {
                    yield return request.SendWebRequest();
                    if (request.result == UnityWebRequest.Result.Success) json = request.downloadHandler.text;
                }
            }
            else if (File.Exists(path))
            {
                json = File.ReadAllText(path);
            }

            OnlineConfig config = null;
            try
            {
                if (json != null) config = JsonUtility.FromJson<OnlineConfig>(json);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Gaston] " + onlineConfigFile + " cannot be read: " + exception.Message);
            }

            if (config == null || IsBlank(config.apiUrl) || IsBlank(config.apiKey) || IsBlank(config.model))
            {
                OnlineStatus = "no online model (" + onlineConfigFile + " missing or not filled in), Gaston uses the local model";
                if (logToConsole) Debug.Log("[Gaston] " + OnlineStatus);
                yield break;
            }

            online = config;
            OnlineStatus = "online model " + config.model + " (" + new Uri(config.apiUrl).Host + ")";
            if (logToConsole) Debug.Log("[Gaston] Online model ready: " + OnlineStatus);
        }

        private static bool IsBlank(string value)
        {
            return string.IsNullOrWhiteSpace(value) || value.StartsWith("PASTE_", StringComparison.Ordinal);
        }

        private void OnEnable()
        {
            GameEvents.GameStateChanged += HandleGameStateChanged;
            GameEvents.TipsShown += HandleTipsShown;
        }

        private void OnDisable()
        {
            GameEvents.GameStateChanged -= HandleGameStateChanged;
            GameEvents.TipsShown -= HandleTipsShown;
            CancelCurrentAnswer();
            StopLocalModel();
        }

        private void OnDestroy()
        {
            Application.quitting -= StopLocalModel;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= HandlePlayModeChanged;
#endif
        }

#if UNITY_EDITOR
        private void HandlePlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change == UnityEditor.PlayModeStateChange.ExitingPlayMode) StopLocalModel();
        }
#endif

        // the warm-up (or an answer) may still run on another thread: if the LLM server stops under it, Unity crashes.
        // Cancel it and wait for it here, before LLM.OnDestroy shuts the server down (called when the game or the
        // Play mode stops, and by the self-check before it closes the editor)
        public void StopLocalModel()
        {
            Task call = localCall;
            localCall = null;
            askedLocalModel = false;
            if (call == null || call.IsCompleted || agent == null) return;

            try
            {
                agent.CancelRequests();
                if (call.Wait(2000)) return;

                // the warm-up reads the whole instructions in one go and does not listen to "cancel" (up to 20 s the
                // first time): keep LLMUnity from stopping the server under it, and stop it ourselves once it is done
                PropertyInfo serviceProperty = typeof(LLM).GetProperty("llmService");
                IDisposable service = llm != null && serviceProperty != null ? serviceProperty.GetValue(llm) as IDisposable : null;
                if (service == null) return;

                serviceProperty.SetValue(llm, null);
                call.ContinueWith(_ =>
                {
                    try
                    {
                        service.Dispose();
                    }
                    catch (Exception)
                    {
                        // the game is gone already: nothing left to tell
                    }
                });
                Debug.Log("[Gaston] The local model is still reading: its server stops as soon as it has finished.");
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Gaston] Could not stop the local model: " + exception.Message);
            }
        }

        private void Update()
        {
            if (readyLogged || !modelFound) return;

            if (llm.failed)
            {
                readyLogged = true;
                ModelStatus = "the local model failed to start, only the online model can answer";
                Debug.LogWarning("[Gaston] " + ModelStatus);
            }
            else if (!warmUpStarted && llm.started && agent.llmAgent != null)
            {
                WarmUp();
            }
            else if (RealModelReady)
            {
                readyLogged = true;
                ModelStatus = modelFile + " loaded in " + Time.realtimeSinceStartup.ToString("0.0") + " s (" + llm.architecture + ")";
                if (logToConsole) Debug.Log("[Gaston] Local model ready: " + ModelStatus);
            }
        }

        // the very first run of a model is slow (it reads the instructions, the graphics card gets ready):
        // do it once at start, so the player's first question is not the one that waits
        private async void WarmUp()
        {
            warmUpStarted = true;
            ModelStatus = "warming up " + modelFile;

            try
            {
                // no word written: only the instructions are read once, so the first answer comes faster
                agent.systemPrompt = instructions;
                await RunLocalModel(null, 0);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Gaston] Warm-up failed: " + exception.Message);
            }

            warmedUp = true;
        }

        // LLMUnity applies numPredict and the other settings in a protected method, called before each request
        private static readonly MethodInfo ApplyLocalSettings =
            typeof(LLMClient).GetMethod("SetCompletionParameters", BindingFlags.Instance | BindingFlags.NonPublic);

        // every call to the local model runs in a task Gaston keeps: when the game stops, he cancels it and waits for it
        // (if LLMUnity stopped its server under a running call, Unity would crash)
        private Task<string> RunLocalModel(string message, int words)
        {
            agent.numPredict = words;
            ApplyLocalSettings?.Invoke(agent, null);
            UndreamAI.LlamaLib.LLMAgent model = agent.llmAgent;

            // addToHistory = false: the model never sees the previous questions
            Task<string> call = Task.Run(() => model.Chat(message, false, null, false, false));
            localCall = call;
            return call;
        }

        public void Ask(string question)
        {
            question = question == null ? "" : question.Trim();
            if (question.Length == 0) return;

            // a new question replaces the answer still being written
            CancelCurrentAnswer();

            string context = garden != null ? garden.Describe() : "Garden state: unknown.\n";

            QuestionCount++;
            IsAnswering = true;
            requestId++;

            if (logToConsole) Debug.Log("[Gaston] Question " + QuestionCount + ": " + question + "\n" + context);

            GameEvents.RaiseGardenerAsked(question);
            QuestionAsked?.Invoke(question);

            string message = context + "\nPlayer's question: " + question;
            if (OnlineModelReady) AskOnlineModel(message, requestId);
            else AskLocalModelOrGiveUp(message, requestId);
        }

        private void AskLocalModelOrGiveUp(string message, int id)
        {
            if (LocalModelReady) AskLocalModel(message, id);
            else SayUnavailable(id);
        }

        // the whole reply at once (no streaming): these services answer in about a second
        private async void AskOnlineModel(string message, int id)
        {
            float start = Time.realtimeSinceStartup;

            if (TestOnline != null)
            {
                TestOnline(message, text => FinishOnlineAnswer(id, message, text, start));
                return;
            }

            string reply = await PostToOnlineModel(message);
            if (this == null) return;
            FinishOnlineAnswer(id, message, reply, start);
        }

        private async Task<string> PostToOnlineModel(string message)
        {
            StringBuilder body = new StringBuilder();
            body.Append("{\"model\":").Append(JsonText(online.model));
            body.Append(",\"messages\":[{\"role\":\"system\",\"content\":").Append(JsonText(instructions));
            body.Append("},{\"role\":\"user\",\"content\":").Append(JsonText(message)).Append("}]");
            body.Append(",\"temperature\":0.4,\"max_tokens\":1024");
            if (!string.IsNullOrWhiteSpace(online.reasoningEffort)) body.Append(",\"reasoning_effort\":").Append(JsonText(online.reasoningEffort));
            body.Append('}');

            UnityWebRequest request = new UnityWebRequest(online.apiUrl, "POST");
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString()));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.SetRequestHeader("Authorization", "Bearer " + online.apiKey);
            request.timeout = Mathf.Max(1, Mathf.CeilToInt(onlineTimeout));
            onlineRequest = request;

            try
            {
                UnityWebRequestAsyncOperation sending = request.SendWebRequest();
                while (!sending.isDone) await Task.Yield();

                string text = request.downloadHandler != null ? request.downloadHandler.text : null;
                OnlineResponse response = null;
                try
                {
                    if (!string.IsNullOrEmpty(text)) response = JsonUtility.FromJson<OnlineResponse>(text);
                }
                catch (Exception)
                {
                    // not JSON (a proxy page, a cut answer): treated as a failure below
                }

                if (request.result == UnityWebRequest.Result.Success && response != null && response.choices != null &&
                    response.choices.Length > 0 && response.choices[0].message != null)
                    return response.choices[0].message.content;

                // 401/403: wrong key, 429: quota or too many requests. Leave the service aside for a while:
                // as long as the service asks (Retry-After, often 1 or 2 s for a per-minute limit), else onlinePause
                long code = request.responseCode;
                if (code == 401 || code == 403 || code == 429)
                {
                    float wait;
                    string retryAfter = request.GetResponseHeader("retry-after");
                    if (code != 429 || !float.TryParse(retryAfter, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out wait)) wait = onlinePause;
                    onlinePausedUntil = Time.realtimeSinceStartup + Mathf.Min(wait, onlinePause);
                }
                string reason = response != null && response.error != null ? response.error.message : request.error;
                bool cancelled = onlineRequest != request; // a newer question replaced this one
                if (!cancelled)
                    Debug.LogWarning("[Gaston] The online model could not answer (" + code + " " + reason + "), the local model answers instead");
                return null;
            }
            finally
            {
                if (onlineRequest == request) onlineRequest = null;
                request.Dispose();
            }
        }

        private void FinishOnlineAnswer(int id, string message, string reply, float start)
        {
            if (id != requestId) return;

            bool cut;
            reply = KeepFirstSentences(RemoveThinking(reply), maxSentences, out cut);
            if (reply.Length == 0)
            {
                // no internet, quota reached, empty answer: the local model takes over
                AskLocalModelOrGiveUp(message, id);
                return;
            }

            if (logToConsole)
                Debug.Log("[Gaston] Online model: " + reply.Length + " characters in " + (Time.realtimeSinceStartup - start).ToString("0.00") + " s");

            Finish(id, reply, GardenerReplySource.OnlineModel);
        }

        // a C# string as a JSON string, quotes included
        private static string JsonText(string value)
        {
            StringBuilder json = new StringBuilder("\"");
            foreach (char letter in value ?? "")
            {
                switch (letter)
                {
                    case '"': json.Append("\\\""); break;
                    case '\\': json.Append("\\\\"); break;
                    case '\n': json.Append("\\n"); break;
                    case '\r': json.Append("\\r"); break;
                    case '\t': json.Append("\\t"); break;
                    default:
                        if (letter < ' ') json.Append("\\u").Append(((int)letter).ToString("x4"));
                        else json.Append(letter);
                        break;
                }
            }

            return json.Append('"').ToString();
        }

        private async void AskLocalModel(string message, int id)
        {
            float start = Time.realtimeSinceStartup;
            float firstWord = -1f;
            string reply = null;
            string replySoFar = "";
            bool longEnough = false;
            askedLocalModel = true;

            Action<string> onPartial = partial =>
            {
                // an old answer must never write over a newer question
                if (id != requestId || longEnough) return;
                if (firstWord < 0f) firstWord = Time.realtimeSinceStartup - start;

                replySoFar = KeepFirstSentences(RemoveThinking(partial), maxSentences, out longEnough);
                ReplyUpdated?.Invoke(replySoFar);

                // the model wants to keep talking: stop it there
                if (longEnough && TestModel == null) agent.CancelRequests();
            };

            try
            {
                if (TestModel != null)
                {
                    TestModel(message, onPartial, text => FinishLocalAnswer(id, text, start, firstWord));
                    return;
                }

                agent.systemPrompt = instructions;
                reply = await RunLocalModel(message, localWords);
                firstWord = Time.realtimeSinceStartup - start;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Gaston] The local model could not answer: " + exception.Message);
            }

            if (this == null) return;
            FinishLocalAnswer(id, longEnough || string.IsNullOrWhiteSpace(reply) ? replySoFar : reply, start, firstWord);
        }

        private void FinishLocalAnswer(int id, string reply, float start, float firstWord)
        {
            if (id != requestId) return;

            bool cut;
            reply = KeepFirstSentences(RemoveThinking(reply), maxSentences, out cut);
            if (reply.Length == 0)
            {
                // the model failed: Gaston says he cannot answer
                SayUnavailable(id);
                return;
            }

            if (logToConsole)
            {
                float total = Time.realtimeSinceStartup - start;
                Debug.Log("[Gaston] Local model: first word after " + Mathf.Max(firstWord, 0f).ToString("0.00") + " s, " +
                          reply.Length + " characters in " + total.ToString("0.00") + " s");
            }

            Finish(id, reply, GardenerReplySource.LocalModel);
        }

        // no AI could answer: Gaston says so and why, he never makes up a pre-written answer
        private void SayUnavailable(int id)
        {
            string reason = OnlineConfigured
                ? "the online AI does not answer and the local AI is not ready"
                : "the online AI is not set up and the local AI is not ready";
            string text = "Sorry, I can't think right now: " + reason + ". Try again in a moment!";
            Finish(id, text, GardenerReplySource.Unavailable);
        }

        private void Finish(int id, string reply, GardenerReplySource source)
        {
            if (id != requestId) return;

            IsAnswering = false;
            askedLocalModel = false;

            if (logToConsole) Debug.Log("[Gaston] Reply (" + source + "): " + reply);
            ReplyFinished?.Invoke(reply, source);
        }

        private void CancelCurrentAnswer()
        {
            if (!IsAnswering) return;

            requestId++;
            IsAnswering = false;
            if (askedLocalModel && TestModel == null && agent != null) agent.CancelRequests();
            askedLocalModel = false;
            UnityWebRequest pending = onlineRequest;
            onlineRequest = null;
            if (pending != null) pending.Abort();
        }

        // every level starts with a fresh count, like the ScoreManager, and Gaston says what the level is about
        private void HandleGameStateChanged(GameState state)
        {
            if (state != GameState.LevelIntro) return;

            CancelCurrentAnswer();
            QuestionCount = 0;

            LevelData level = GameManager.Instance != null ? GameManager.Instance.CurrentLevel : null;
            if (readLevelIntro && level != null && !string.IsNullOrWhiteSpace(level.introText)) Say(level.introText);
        }

        // the tips of the day, written by the hints with TextMesh Pro colours: said as they are, without the model,
        // the colours become Gaston's gold keywords
        private void HandleTipsShown(string tips)
        {
            if (!readTips || string.IsNullOrWhiteSpace(tips)) return;

            string text = ColourTag.Replace(tips, "[gold]$1[/gold]");
            text = AnyTag.Replace(text, "");
            TipsGiven?.Invoke();
            Say(text);
        }

        private static readonly System.Text.RegularExpressions.Regex ColourTag =
            new System.Text.RegularExpressions.Regex(@"<color=[^>]*>(.*?)</color>", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        private static readonly System.Text.RegularExpressions.Regex AnyTag =
            new System.Text.RegularExpressions.Regex(@"<[^>]{1,40}>");

        // a written line (level intro, tips): shown in the bubble and spoken, no model, not counted as a question
        public void Say(string text)
        {
            text = RemoveThinking(text);
            if (text.Length == 0) return;

            CancelCurrentAnswer();
            requestId++;
            Finish(requestId, text, GardenerReplySource.Notice);
        }

        private string FindModelFile()
        {
            string[] places =
            {
                LLM.GetLLMManagerAssetRuntime(modelFile),
                Path.Combine(LLMUnitySetup.modelDownloadPath, modelFile),
                Path.Combine(Application.streamingAssetsPath, modelFile),
                Path.Combine(Application.persistentDataPath, modelFile)
            };

            foreach (string place in places)
            {
                if (!string.IsNullOrEmpty(place) && File.Exists(place)) return place.Replace('\\', '/');
            }

            return null;
        }

        // keeps the first sentences of a text; cut = there was more after them
        private static string KeepFirstSentences(string text, int count, out bool cut)
        {
            cut = false;
            if (count <= 0) return text;

            int sentences = 0;
            int sentenceStart = 0;
            for (int i = 0; i < text.Length - 1; i++)
            {
                char letter = text[i];
                bool endsSentence = letter == '.' || letter == '!' || letter == '?' || letter == '…';
                if (!endsSentence || !char.IsWhiteSpace(text[i + 1])) continue;

                // "Ah !" or "Oui." is not a sentence of its own
                if (i - sentenceStart < 15) continue;

                sentenceStart = i + 1;
                sentences++;
                if (sentences < count) continue;

                cut = true;
                return text.Substring(0, i + 1);
            }

            return text;
        }

        // some models write their reasoning between <think> tags before the answer: the player never sees it
        private static string RemoveThinking(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";

            int end = text.LastIndexOf("</think>", StringComparison.OrdinalIgnoreCase);
            if (end >= 0) text = text.Substring(end + "</think>".Length);
            else if (text.TrimStart().StartsWith("<think>", StringComparison.OrdinalIgnoreCase)) return "";

            // and some start with their own name, as in the examples ("Gaston : ...")
            text = text.Trim();
            int colon = text.IndexOf(':');
            if (colon >= 6 && colon <= 8 && text.StartsWith("Gaston", StringComparison.OrdinalIgnoreCase)) text = text.Substring(colon + 1);

            // one line only, whatever the model writes
            return string.Join(" ", text.Split(new[] { '\r', '\n', ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
