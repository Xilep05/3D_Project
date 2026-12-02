using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SherpaOnnx;
using UnityEngine;

namespace GardenWise
{
    // owner 5 - Gaston's ears and voice, both on the device (sherpa-onnx, no server):
    // microphone -> text -> GardenerDialogue.Ask, and reply -> speech
    // the model files sit in StreamingAssets; without them the voice simply stays off, the rest of Gaston works
    public class GardenerVoice : MonoBehaviour
    {
        public enum VoiceState
        {
            Idle,
            Listening,
            Transcribing
        }

        [SerializeField] private GardenerDialogue dialogue;
        [SerializeField] private AudioSource speaker;
        [Tooltip("Processor threads for each voice model.")]
        [SerializeField] private int threads = 6;

        [Header("Listening")]
        [Tooltip("Folder in StreamingAssets. Parakeet (encoder / decoder / joiner .int8.onnx + tokens.txt) " +
                 "or Whisper (<name>-encoder.int8.onnx, <name>-decoder.int8.onnx, <name>-tokens.txt).")]
        [SerializeField] private string listenFolder = "Gardener/stt-parakeet";
        [Tooltip("Name of the microphone to use (the Console lists them at start). Empty = the default microphone " +
                 "chosen in the sound settings of Windows or macOS.")]
        [SerializeField] private string microphone = "";
        [SerializeField] private int maxListenSeconds = 20;
        [Tooltip("In the editor, keeps the last recording in Logs/GardenerLastRecording.wav to hear what the microphone really caught.")]
        [SerializeField] private bool keepLastRecording = true;

        [Header("Speaking: Kokoro (natural), Supertonic 2 (fastest), or Pocket TTS (copies a recorded voice, slower)")]
        [Tooltip("Folder in StreamingAssets. Kokoro: model.int8.onnx, voices.bin, espeak-ng-data. Supertonic: voice.bin, tts.json, *.int8.onnx. " +
                 "Pocket TTS: lm_main.int8.onnx, lm_flow.int8.onnx... When it is missing, Gardener/tts-supertonic then Gardener/tts-pocket are tried.")]
        [SerializeField] private string speakFolder = "Gardener/tts-supertonic";
        [SerializeField] private bool speakReplies = true;
        [Tooltip("Supertonic: which of its voices Gaston uses (0 to 9, men from 5; GARDENER_CHECK=voices saves them in Logs/GardenerVoices).")]
        [SerializeField] private int speakerId = 5;
        [Tooltip("Kokoro: which of its voices Gaston uses (American men 11 to 19, British men 24 to 27).")]
        [SerializeField] private int kokoroSpeakerId = 16;
        [Tooltip("1 = normal speed.")]
        [Range(0.7f, 1.4f)] [SerializeField] private float speakingSpeed = 1.05f;
        [Tooltip("Supertonic: more steps = a cleaner voice, a little slower to prepare.")]
        [Range(2, 10)] [SerializeField] private int qualitySteps = 10;
        [Tooltip("Pocket TTS only: Gaston speaks with the voice of this short recording (about 10 s of one person talking).")]
        [SerializeField] private AudioClip voiceSample;
        [Tooltip("How lively the voice is. Low = flat but steady, high = more intonation, sometimes a strange word.")]
        [Range(0.4f, 1.2f)] [SerializeField] private float liveliness = 0.7f;
        [Tooltip("1 = the natural pauses of the voice. Lower = shorter pauses, faster delivery.")]
        [Range(0.2f, 1f)] [SerializeField] private float pauses = 1f;
        [Tooltip("Pocket TTS only: how many sentences Gaston prepares in one go. 1 = he starts talking sooner, more = the reply flows better. " +
                 "Supertonic always says the whole reply in one go.")]
        [Range(1, 4)] [SerializeField] private int sentencesTogether = 1;

        public VoiceState State { get; private set; }

        // why the last recording gave nothing ("" when all is well)
        public string LastProblem { get; private set; } = "";

        // one line for the Console and the tests: are the models really loaded?
        public string Status { get; private set; } = "voice loading";

        public bool ModelsLoaded { get; private set; }

        public bool CanListen
        {
            get { return recognizer != null && Microphone.devices.Length > 0; }
        }

        public bool CanSpeak
        {
            get { return tts != null && (UsesBuiltInVoices || sampleAudio != null); }
        }

        // Kokoro and Supertonic have their own voices (a speaker id); Pocket TTS copies voiceSample
        public bool UsesBuiltInVoices
        {
            get { return supertonic || kokoro; }
        }

        public int VoiceCount { get; private set; }

        // "tts-kokoro", "tts-supertonic"...: the folder of the voice in use
        public string VoiceName { get; private set; } = "";

        public int SpeakerId
        {
            get { return kokoro ? kokoroSpeakerId : speakerId; }
            set { if (kokoro) kokoroSpeakerId = value; else speakerId = value; }
        }

        public bool IsSpeaking
        {
            get { return speaker.isPlaying || preparing || sentencesToSay.Count > 0 || clipsToPlay.Count > 0; }
        }

        // samples per second of what Synthesize returns (given by the voice model)
        public int SpeechSampleRate { get; private set; } = 24000;

        // the chosen microphone, else the default one of the computer (null): the one set in the sound settings,
        // never a guess from the list (on a PC with a headset it can start with a virtual device that sends only silence)
        private string Device
        {
            get
            {
                if (!string.IsNullOrEmpty(microphone) && Array.IndexOf(Microphone.devices, microphone) >= 0) return microphone;
                return null;
            }
        }

        private static readonly Regex Tags = new Regex(@"<[^>]{1,24}>");
        private static readonly OfflineTtsCallbackProgressWithArg KeepGoing = OnSpeechProgress;

        private readonly object listenLock = new object();
        private readonly object speakLock = new object();
        private readonly Queue<string> sentencesToSay = new Queue<string>();
        private readonly Queue<AudioClip> clipsToPlay = new Queue<AudioClip>();

        private OfflineRecognizer recognizer;
        private OfflineTts tts;
        private float[] sampleAudio;
        private bool supertonic;
        private bool kokoro;
        [Tooltip("Language of the voice and of the listening (the game is in English).")]
        [SerializeField] private string speechLanguage = "en";
        private int sampleRate;
        private AudioClip recording;
        private AudioClip playingClip;
        private int spokenCharacters;
        private int speechSession;
        private bool preparing;
        private bool destroyed;

        private void OnEnable()
        {
            dialogue.QuestionAsked += HandleQuestionAsked;
            dialogue.ReplyUpdated += HandleReplyUpdated;
            dialogue.ReplyFinished += HandleReplyFinished;
        }

        private void OnDisable()
        {
            dialogue.QuestionAsked -= HandleQuestionAsked;
            dialogue.ReplyUpdated -= HandleReplyUpdated;
            dialogue.ReplyFinished -= HandleReplyFinished;
        }

        private void Start()
        {
            SetVoiceSample(voiceSample);
            LoadModels();
        }

        private void Update()
        {
            // the recording stops by itself after maxListenSeconds
            if (State == VoiceState.Listening && !Microphone.IsRecording(Device)) StopListening();

            if (!preparing && sentencesToSay.Count > 0) PrepareNextSentence();

            if (!speaker.isPlaying && clipsToPlay.Count > 0)
            {
                if (playingClip != null) Destroy(playingClip);
                playingClip = clipsToPlay.Dequeue();
                speaker.clip = playingClip;
                speaker.Play();
            }
        }

        private void OnDestroy()
        {
            destroyed = true;
            if (Microphone.IsRecording(Device)) Microphone.End(Device);

            // the locks wait for a transcription or a sentence still being computed
            lock (listenLock)
            {
                if (recognizer != null) recognizer.Dispose();
                recognizer = null;
            }

            lock (speakLock)
            {
                if (tts != null) tts.Dispose();
                tts = null;
            }
        }

        // ------------------------------------------------------------------ loading

        // the models load on another thread so the game does not freeze
        private async void LoadModels()
        {
            string listenPath = Path.Combine(Application.streamingAssetsPath, listenFolder);
            string speakPath = Path.Combine(Application.streamingAssetsPath, speakFolder);
            string language = speechLanguage;
            float start = Time.realtimeSinceStartup;
            string problem = "";

            try
            {
                PreloadOnnxRuntime();

                // the chosen voice first; the other folders still work on a computer that only has one of them
                if (!Directory.Exists(speakPath)) speakPath = Path.Combine(Application.streamingAssetsPath, "Gardener/tts-supertonic");
                if (!Directory.Exists(speakPath)) speakPath = Path.Combine(Application.streamingAssetsPath, "Gardener/tts-pocket");

                if (Directory.Exists(speakPath))
                {
                    supertonic = File.Exists(Path.Combine(speakPath, "voice.bin"));
                    kokoro = File.Exists(Path.Combine(speakPath, "voices.bin"));
                    VoiceName = Path.GetFileName(speakPath);
                    OfflineTts loaded = await Task.Run(() => CreateTts(speakPath));
                    if (destroyed) loaded.Dispose();
                    else
                    {
                        tts = loaded;
                        SpeechSampleRate = loaded.SampleRate;
                        VoiceCount = UsesBuiltInVoices ? loaded.NumSpeakers : 1;
                    }
                }
                else problem += " No speaking model in " + speakPath + ".";

                if (Directory.Exists(listenPath))
                {
                    OfflineRecognizer loaded = await Task.Run(() => CreateRecognizer(listenPath, language));
                    if (destroyed) loaded.Dispose();
                    else recognizer = loaded;
                }
                else problem += " No listening model in " + listenPath + ".";
            }
            catch (Exception exception)
            {
                // library missing on this platform, or a broken model file: Gaston stays silent but keeps working
                problem += " " + exception.GetType().Name + ": " + exception.Message;
            }

            if (destroyed) return;
            if (tts != null && !UsesBuiltInVoices && sampleAudio == null) problem += " No voice sample on GardenerVoice: Gaston cannot speak.";
            if (OpenedFromUnityHub) problem += " " + PermissionHint;

            ModelsLoaded = true;
            Status = "speaking " + (CanSpeak ? "ready (" + Path.GetFileName(speakPath) + (UsesBuiltInVoices ? ", voice " + SpeakerId + " of " + VoiceCount : "") + ")" : "off") +
                     ", listening " + (recognizer != null ? "ready (" + listenFolder + ")" : "off") +
                     ", microphones: " + Microphone.devices.Length + " (" + string.Join(", ", Microphone.devices) + "), listens with " + (Device ?? "the default one") +
                     " (loaded in " + (Time.realtimeSinceStartup - start).ToString("0.0") + " s)" + problem;

            if (problem.Length > 0) Debug.LogWarning("[Gaston] Voice: " + Status);
            else Debug.Log("[Gaston] Voice: " + Status);
        }

        private OfflineTts CreateTts(string folder)
        {
            OfflineTtsConfig config = new OfflineTtsConfig();
            config.Model.NumThreads = threads;
            config.Model.Provider = "cpu";

            if (File.Exists(Path.Combine(folder, "voices.bin")))
            {
                // Kokoro (hexgrad, 82M): the most natural of the three, about 5 times faster than real time
                config.Model.Kokoro.Model = Path.Combine(folder, "model.int8.onnx");
                config.Model.Kokoro.Voices = Path.Combine(folder, "voices.bin");
                config.Model.Kokoro.Tokens = Path.Combine(folder, "tokens.txt");
                config.Model.Kokoro.DataDir = Path.Combine(folder, "espeak-ng-data");
                string lexicon = Path.Combine(folder, "lexicon-us-en.txt");
                if (File.Exists(lexicon)) config.Model.Kokoro.Lexicon = lexicon;
                config.Model.Kokoro.Lang = "en-us";
                config.Model.Kokoro.LengthScale = 1f;
                return new OfflineTts(config);
            }

            if (File.Exists(Path.Combine(folder, "voice.bin")))
            {
                // Supertonic 2 (Supertone): about 50 times faster than real time, its own voices, English first
                config.Model.Supertonic.DurationPredictor = Path.Combine(folder, "duration_predictor.int8.onnx");
                config.Model.Supertonic.TextEncoder = Path.Combine(folder, "text_encoder.int8.onnx");
                config.Model.Supertonic.VectorEstimator = Path.Combine(folder, "vector_estimator.int8.onnx");
                config.Model.Supertonic.Vocoder = Path.Combine(folder, "vocoder.int8.onnx");
                config.Model.Supertonic.TtsJson = Path.Combine(folder, "tts.json");
                config.Model.Supertonic.UnicodeIndexer = Path.Combine(folder, "unicode_indexer.bin");
                config.Model.Supertonic.VoiceStyle = Path.Combine(folder, "voice.bin");
                return new OfflineTts(config);
            }

            // Pocket TTS: no built-in voice, the model copies the voice of the sample given with each sentence
            config.Model.Pocket.LmFlow = Path.Combine(folder, "lm_flow.int8.onnx");
            config.Model.Pocket.LmMain = Path.Combine(folder, "lm_main.int8.onnx");
            config.Model.Pocket.Encoder = Path.Combine(folder, "encoder.onnx");
            config.Model.Pocket.Decoder = Path.Combine(folder, "decoder.int8.onnx");
            config.Model.Pocket.TextConditioner = Path.Combine(folder, "text_conditioner.onnx");
            config.Model.Pocket.VocabJson = Path.Combine(folder, "vocab.json");
            config.Model.Pocket.TokenScoresJson = Path.Combine(folder, "token_scores.json");
            return new OfflineTts(config);
        }

        private OfflineRecognizer CreateRecognizer(string folder, string language)
        {
            OfflineRecognizerConfig config = new OfflineRecognizerConfig();
            config.ModelConfig.NumThreads = threads;
            config.ModelConfig.Provider = "cpu";

            if (File.Exists(Path.Combine(folder, "joiner.int8.onnx")))
            {
                // Parakeet (NVIDIA): finds the language by itself
                config.ModelConfig.Transducer.Encoder = Path.Combine(folder, "encoder.int8.onnx");
                config.ModelConfig.Transducer.Decoder = Path.Combine(folder, "decoder.int8.onnx");
                config.ModelConfig.Transducer.Joiner = Path.Combine(folder, "joiner.int8.onnx");
                config.ModelConfig.Tokens = Path.Combine(folder, "tokens.txt");
                config.ModelConfig.ModelType = "nemo_transducer";
                return new OfflineRecognizer(config);
            }

            // Whisper: the files start with the model name ("small-encoder.int8.onnx")
            string[] encoders = Directory.GetFiles(folder, "*-encoder.int8.onnx");
            if (encoders.Length == 0) throw new FileNotFoundException("no listening model in " + folder);

            string name = Path.GetFileName(encoders[0]).Replace("-encoder.int8.onnx", "");
            config.ModelConfig.Whisper.Encoder = encoders[0];
            config.ModelConfig.Whisper.Decoder = Path.Combine(folder, name + "-decoder.int8.onnx");
            config.ModelConfig.Whisper.Language = language;
            config.ModelConfig.Whisper.Task = "transcribe";
            config.ModelConfig.Tokens = Path.Combine(folder, name + "-tokens.txt");
            return new OfflineRecognizer(config);
        }

        // ------------------------------------------------------------------ listening

        // for a microphone button: one call to start talking, one call when finished
        public void ToggleListening()
        {
            if (State == VoiceState.Listening) StopListening();
            else if (State == VoiceState.Idle) StartListening();
        }

        public void StartListening()
        {
            if (State != VoiceState.Idle) return;

            LastProblem = "";
            if (!ModelsLoaded)
            {
                LastProblem = "My ears are waking up… try again in a few seconds!";
                return;
            }

            if (recognizer == null)
            {
                LastProblem = "My ears are not ready: the listening model is missing on this computer.";
                return;
            }

            if (Microphone.devices.Length == 0)
            {
                LastProblem = "I can't find a microphone. Plug one in and try again!";
                return;
            }

            // Gaston stops talking to listen, and does not record his own voice
            StopSpeaking();
            recording = Microphone.Start(Device, false, maxListenSeconds, 16000);

            // a microphone the system refuses does not record at all: Gaston says it instead of listening to nothing
            if (recording == null || !Microphone.IsRecording(Device))
            {
                Debug.LogWarning("[Gaston] Voice: the microphone \"" + (Device ?? "default") + "\" did not start (" +
                                 string.Join(", ", Microphone.devices) + "). " + PermissionHint);
                if (recording != null) Destroy(recording);
                recording = null;
                LastProblem = "My microphone won't start. Check that it is allowed in the computer settings!";
                return;
            }

            State = VoiceState.Listening;
            Debug.Log("[Gaston] Voice: listening with " + (Device ?? "the default microphone"));
        }

        // macOS gives the microphone permission of the app that opened Unity: Unity Hub never asks for it, so the editor
        // opened from the Hub records only silence even when Unity itself is allowed
        private static bool OpenedFromUnityHub
        {
            get
            {
                return Application.platform == RuntimePlatform.OSXEditor &&
                       Array.Exists(Environment.GetCommandLineArgs(), arg => string.Equals(arg, "-useHub", StringComparison.OrdinalIgnoreCase));
            }
        }

        private static string PermissionHint
        {
            get
            {
                if (OpenedFromUnityHub)
                    return "Unity was opened from Unity Hub, which has no microphone permission on macOS: quit Unity and open it on its own " +
                           "(open -a <Unity.app> --args -projectPath <project>).";
                return "Check that it is allowed (Windows: Settings > Privacy > Microphone, and the default input in the sound settings; " +
                       "macOS: System Settings > Privacy & Security > Microphone for Unity).";
            }
        }

        public void StopListening()
        {
            if (State != VoiceState.Listening) return;

            bool stillRecording = Microphone.IsRecording(Device);
            int length = stillRecording ? Microphone.GetPosition(Device) : recording.samples;
            Microphone.End(Device);
            Debug.Log("[Gaston] Voice: stopped listening, " + (length / (float)recording.frequency).ToString("0.0") + " s recorded" +
                      (stillRecording ? "" : " (the recording had already stopped)"));

            float[] samples = new float[0];
            int rate = recording.frequency;
            if (length > 0)
            {
                float[] raw = new float[length * recording.channels];
                recording.GetData(raw, 0);
                samples = ToMono(raw, recording.channels);
            }

            Destroy(recording);
            recording = null;
            TranscribeAndAsk(samples, rate);
        }

        private async void TranscribeAndAsk(float[] samples, int rate)
        {
            State = VoiceState.Transcribing;
            string text = "";
            float loudest = GetLoudest(samples);

#if UNITY_EDITOR
            if (keepLastRecording && samples.Length > 0) SaveWav("Logs/GardenerLastRecording.wav", samples, rate);
#endif

            // a recording too short or silent would make the model invent words
            if (samples.Length > rate * 0.3f && loudest > 0.02f)
            {
                try
                {
                    // a quiet microphone is brought up to a normal level first
                    text = await Transcribe(Amplify(samples, loudest), rate);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[Gaston] Voice: could not transcribe: " + exception.Message);
                }
            }

            if (destroyed) return;
            State = VoiceState.Idle;

            // exactly zero everywhere: the microphone sent nothing at all (blocked by the system, or a device that is not on)
            if (samples.Length > 0 && loudest == 0f)
            {
                Debug.LogWarning("[Gaston] Voice: the microphone \"" + (Device ?? "default") + "\" sent only silence. It may be the wrong one " +
                                 "(default input in the sound settings, or the Microphone field of GardenerVoice: " +
                                 string.Join(", ", Microphone.devices) + "). " + PermissionHint);
                LastProblem = OpenedFromUnityHub
                    ? "My microphone gets no sound: Unity was opened from Unity Hub, which has no microphone access on a Mac. Open Unity without the Hub!"
                    : "My microphone gets no sound. Check that it is allowed in the computer settings!";
                return;
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                LastProblem = "I didn't understand what you said. Say it again, a bit closer to the microphone!";
                return;
            }

            Debug.Log("[Gaston] Voice: heard \"" + text + "\" (" + (samples.Length / (float)rate).ToString("0.0") +
                      " s, loudest sample " + loudest.ToString("0.00") + ")");
            dialogue.Ask(text);
        }

        // sound -> text, on another thread (also used directly by the self-check)
        public Task<string> Transcribe(float[] samples, int rate)
        {
            return Task.Run(() =>
            {
                lock (listenLock)
                {
                    if (recognizer == null) return "";

                    using (OfflineStream stream = recognizer.CreateStream())
                    {
                        stream.AcceptWaveform(rate, samples);
                        recognizer.Decode(stream);
                        return (stream.Result.Text ?? "").Trim();
                    }
                }
            });
        }

        // ------------------------------------------------------------------ speaking

        // the recording whose voice Gaston copies (it must be readable: "Decompress On Load" in its import settings)
        public void SetVoiceSample(AudioClip clip)
        {
            voiceSample = clip;
            sampleAudio = null;
            if (clip == null) return;

            float[] raw = new float[clip.samples * clip.channels];
            if (!clip.GetData(raw, 0))
            {
                Debug.LogWarning("[Gaston] Voice: cannot read the voice sample " + clip.name + ".");
                return;
            }

            sampleAudio = ToMono(raw, clip.channels);
            sampleRate = clip.frequency;
        }

        private void HandleQuestionAsked(string question)
        {
            StopSpeaking();
        }

        private void HandleReplyUpdated(string replySoFar)
        {
            QueueSentences(replySoFar, false);
        }

        private void HandleReplyFinished(string reply, GardenerReplySource source)
        {
            // a written line (level intro, tips) comes without a question: what was said before is over
            if (source == GardenerReplySource.Notice) StopSpeaking();
            QueueSentences(reply, true);
        }

        // sentence by sentence: Gaston starts talking while the model is still writing the rest
        private void QueueSentences(string reply, bool final)
        {
            if (!speakReplies || !CanSpeak) return;

            string plain = Tags.Replace(GardenerMarkup.ToPlainText(reply, !final), "");
            while (spokenCharacters < plain.Length)
            {
                int end = FindBreathEnd(plain, spokenCharacters, final);
                if (end < 0) break;

                string breath = plain.Substring(spokenCharacters, end - spokenCharacters).Trim();
                spokenCharacters = end;
                if (breath.Length > 0) sentencesToSay.Enqueue(breath);
            }
        }

        // the whole reply as one sound, cut exactly like the live voice (for the test recordings)
        public async Task<float[]> SynthesizeReply(string text)
        {
            List<float> all = new List<float>();
            int from = 0;

            while (from < text.Length)
            {
                int end = FindBreathEnd(text, from, true);
                float[] part = await Synthesize(text.Substring(from, end - from).Trim());
                if (part != null) all.AddRange(part);
                from = end;
            }

            return all.ToArray();
        }

        public void Speak(string text)
        {
            StopSpeaking();
            bool wasSpeaking = speakReplies;
            speakReplies = true;
            QueueSentences(text, true);
            speakReplies = wasSpeaking;
        }

        public void StopSpeaking()
        {
            speechSession++;
            spokenCharacters = 0;
            sentencesToSay.Clear();
            while (clipsToPlay.Count > 0) Destroy(clipsToPlay.Dequeue());
            speaker.Stop();
        }

        private async void PrepareNextSentence()
        {
            preparing = true;
            int session = speechSession;
            string sentence = sentencesToSay.Dequeue();
            float[] samples = null;

            try
            {
                samples = await Synthesize(sentence);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[Gaston] Voice: could not say \"" + sentence + "\": " + exception.Message);
            }

            preparing = false;

            // the player asked something else meanwhile: this sentence is not wanted any more
            if (destroyed || session != speechSession || samples == null || samples.Length == 0) return;

            AudioClip clip = AudioClip.Create("Gaston", samples.Length, 1, SpeechSampleRate, false);
            clip.SetData(samples, 0);
            clipsToPlay.Enqueue(clip);
        }

        // text -> sound, on another thread (also used directly by the self-check)
        public Task<float[]> Synthesize(string text)
        {
            float[] reference = sampleAudio;
            int referenceRate = sampleRate;
            float chosenPauses = pauses;
            string chosenLiveliness = liveliness.ToString("0.00", CultureInfo.InvariantCulture);
            int voice = SpeakerId;
            float speed = speakingSpeed;
            int steps = qualitySteps;
            string lang = speechLanguage;

            if (kokoro)
            {
                return Task.Run(() =>
                {
                    lock (speakLock)
                    {
                        if (tts == null) return null;

                        OfflineTtsGenerationConfig config = new OfflineTtsGenerationConfig();
                        config.Sid = Mathf.Clamp(voice, 0, Mathf.Max(0, VoiceCount - 1));
                        config.Speed = speed;
                        config.SilenceScale = chosenPauses * 0.2f;

                        OfflineTtsGeneratedAudio audio = tts.GenerateWithConfig(text, config, KeepGoing);
                        float[] samples = audio.Samples;
                        audio.Dispose();
                        return samples;
                    }
                });
            }

            if (supertonic)
            {
                return Task.Run(() =>
                {
                    lock (speakLock)
                    {
                        if (tts == null) return null;

                        OfflineTtsGenerationConfig config = new OfflineTtsGenerationConfig();
                        config.Sid = Mathf.Clamp(voice, 0, Mathf.Max(0, VoiceCount - 1));
                        config.Speed = speed;
                        config.NumSteps = steps;
                        config.SilenceScale = chosenPauses * 0.2f;
                        config.Extra["lang"] = lang;

                        OfflineTtsGeneratedAudio audio = tts.GenerateWithConfig(text, config, KeepGoing);
                        float[] samples = audio.Samples;
                        audio.Dispose();
                        return samples;
                    }
                });
            }

            return Task.Run(() =>
            {
                lock (speakLock)
                {
                    if (tts == null || reference == null) return null;

                    OfflineTtsGenerationConfig config = new OfflineTtsGenerationConfig();
                    config.ReferenceAudio = reference;
                    config.ReferenceSampleRate = referenceRate;
                    config.SilenceScale = chosenPauses;
                    config.Extra["max_reference_audio_len"] = 12;
                    config.Extra["temperature"] = chosenLiveliness;

                    // the text given here is already one "breath": the engine must not cut it again
                    config.Extra["min_char_in_sentence"] = 1000;
                    config.Extra["max_char_in_sentence"] = 2000;

                    OfflineTtsGeneratedAudio audio = tts.GenerateWithConfig(text, config, KeepGoing);
                    float[] samples = audio.Samples;
                    audio.Dispose();
                    return samples;
                }
            });
        }

        [AOT.MonoPInvokeCallback(typeof(OfflineTtsCallbackProgressWithArg))]
        private static int OnSpeechProgress(IntPtr samples, int count, float progress, IntPtr arg)
        {
            return 1;
        }

        // ------------------------------------------------------------------ small helpers

        // end of the next group of sentences said in one go, -1 when the group is not complete yet
        // a very short sentence ("Ah non !") never goes alone: said by itself it sounds flat
        private int FindBreathEnd(string text, int from, bool final)
        {
            int end = from;
            // Supertonic is fast enough to say the whole reply in one breath: the intonation flows across the sentences.
            // Kokoro says the first sentence alone so Gaston starts talking sooner, then the rest in one breath
            int together = supertonic ? 8 : kokoro ? (from == 0 ? 1 : 8) : sentencesTogether;
            for (int count = 0; count < together || end - from < 40; count++)
            {
                int next = FindSentenceEnd(text, end, final);
                if (next < 0) return -1;

                end = next;
                if (end >= text.Length) break;
            }

            return end;
        }

        // end of the first sentence after "from" (position just after its punctuation), -1 when it is not finished yet
        private static int FindSentenceEnd(string text, int from, bool final)
        {
            for (int i = from; i < text.Length; i++)
            {
                char letter = text[i];
                if (letter != '.' && letter != '!' && letter != '?' && letter != '…') continue;

                bool lastLetter = i == text.Length - 1;
                if (lastLetter ? final : char.IsWhiteSpace(text[i + 1])) return i + 1;
            }

            return final ? text.Length : -1;
        }

        private static float[] ToMono(float[] samples, int channels)
        {
            if (channels <= 1) return samples;

            float[] mono = new float[samples.Length / channels];
            for (int i = 0; i < mono.Length; i++)
            {
                float sum = 0f;
                for (int c = 0; c < channels; c++) sum += samples[i * channels + c];
                mono[i] = sum / channels;
            }

            return mono;
        }

        private static float GetLoudest(float[] samples)
        {
            float loudest = 0f;
            foreach (float sample in samples) loudest = Mathf.Max(loudest, Mathf.Abs(sample));
            return loudest;
        }

        // louder copy whose loudest sample reaches 0.9 (never more than 20 times louder)
        private static float[] Amplify(float[] samples, float loudest)
        {
            float gain = Mathf.Min(0.9f / Mathf.Max(loudest, 0.0001f), 20f);
            if (gain <= 1.05f) return samples;

            float[] louder = new float[samples.Length];
            for (int i = 0; i < samples.Length; i++) louder[i] = samples[i] * gain;
            return louder;
        }

        // 16-bit mono WAV file
        public static void SaveWav(string path, float[] samples, int rate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (BinaryWriter writer = new BinaryWriter(File.Create(path)))
            {
                int dataSize = samples.Length * 2;
                writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
                writer.Write(36 + dataSize);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
                writer.Write(16);
                writer.Write((short)1);
                writer.Write((short)1);
                writer.Write(rate);
                writer.Write(rate * 2);
                writer.Write((short)2);
                writer.Write((short)16);
                writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
                writer.Write(dataSize);
                foreach (float sample in samples) writer.Write((short)(Mathf.Clamp(sample, -1f, 1f) * 32767f));
            }
        }

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryW(string path);
#endif

        // Windows keeps an old onnxruntime.dll in System32: load ours first, or the voice library picks the wrong one
        private static void PreloadOnnxRuntime()
        {
#if UNITY_EDITOR_WIN
            string[] found = Directory.GetFiles(Path.Combine(Application.dataPath, "_Project"), "onnxruntime.dll", SearchOption.AllDirectories);
            if (found.Length > 0) LoadLibraryW(found[0]);
#elif UNITY_STANDALONE_WIN
            string path = Path.Combine(Application.dataPath, "Plugins", "x86_64", "onnxruntime.dll");
            if (File.Exists(path)) LoadLibraryW(path);
#endif
        }
    }
}
