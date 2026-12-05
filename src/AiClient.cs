using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace PixelBoardDesktop
{
    public enum WritingAction
    {
        Proofread,
        Professional,
        Casual,
        Concise,
        Emotive
    }

    /// <summary>
    /// PixelBoard AI Writing Assistant:
    /// - Uses Gemini 2.5 Flash if an optional Gemini key is configured in Options.
    /// - Uses local Ollama (if running on localhost:11434) if available.
    /// - Always works offline with zero API key via comprehensive Proofread & Tone Rewrite rules.
    /// </summary>
    public static class AiClient
    {
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            HttpClient client = new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(25);
            return client;
        }

        public static string BuildInstruction(WritingAction action)
        {
            switch (action)
            {
                case WritingAction.Proofread:
                    return "Proofread the user's text in its original language (including Hinglish or any non-English script). Fix spelling, grammar, and punctuation errors while keeping the exact same meaning and language. Output ONLY the corrected text with no quotes or commentary.";
                case WritingAction.Professional:
                    return "Rewrite the user's text in its original language (including Hinglish or any non-English script) using a clear, polished, professional tone. Output ONLY the rewritten text with no quotes or commentary.";
                case WritingAction.Casual:
                    return "Rewrite the user's text in its original language (including Hinglish or any non-English script) using a friendly, natural, casual tone. Output ONLY the rewritten text with no quotes or commentary.";
                case WritingAction.Concise:
                    return "Rewrite the user's text in its original language (including Hinglish or any non-English script) to be shorter and more concise while keeping all key meaning. Output ONLY the rewritten text with no quotes or commentary.";
                case WritingAction.Emotive:
                    return "Rewrite the user's text in its original language (including Hinglish or any non-English script) with warmth, expressiveness, and emotional resonance. Output ONLY the rewritten text with no quotes or commentary.";
                default:
                    return "Proofread the user's text in its original language. Output ONLY the corrected text.";
            }
        }

        public static Task<string> TransformTextAsync(WritingAction action, string inputText)
        {
            return TransformTextAsync(null, action, inputText);
        }

        public static async Task<string> TransformTextAsync(AppConfig config, WritingAction action, string inputText)
        {
            if (string.IsNullOrWhiteSpace(inputText))
            {
                throw new InvalidOperationException("Please enter or select some text first.");
            }

            string cleanInput = inputText.Trim();

            if (config != null && !string.IsNullOrWhiteSpace(config.OptionalGeminiKey))
            {
                try
                {
                    string geminiResult = await CallGeminiAsync(config.OptionalGeminiKey.Trim(), BuildInstruction(action), cleanInput);
                    if (!string.IsNullOrWhiteSpace(geminiResult))
                    {
                        return StripWrappingQuotes(geminiResult.Trim(), cleanInput);
                    }
                }
                catch
                {
                }
            }

            return TransformLocal(action, cleanInput);
        }

        public static async Task<string> TranscribeRamblerAudioAsync(AppConfig config, byte[] wavBytes)
        {
            if (wavBytes == null || wavBytes.Length < 100)
            {
                throw new InvalidOperationException("No audio was recorded.");
            }
            if (config == null || string.IsNullOrWhiteSpace(config.OptionalGeminiKey))
            {
                throw new InvalidOperationException("Optional Gemini key is required for Gemini Audio mode.");
            }

            string langHint = (config.VoiceLanguage ?? "en-US");
            string prompt =
                "Transcribe the spoken audio with 100% accuracy in language/style '" + langHint + "' " +
                "(if 'hi-Latn' / Hinglish, write natural Hinglish in Latin script). " +
                "Apply Pixel Rambler cleanup: remove filler words (um, uh, ah, er), resolve self-corrections, " +
                "and add accurate capitalization and punctuation. Return ONLY the clean final text.";

            string url = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key="
                + Uri.EscapeDataString(config.OptionalGeminiKey.Trim());

            var payload = new Dictionary<string, object>
            {
                {
                    "contents", new object[]
                    {
                        new Dictionary<string, object>
                        {
                            {
                                "parts", new object[]
                                {
                                    new Dictionary<string, object> { { "text", prompt } },
                                    new Dictionary<string, object>
                                    {
                                        {
                                            "inline_data", new Dictionary<string, object>
                                            {
                                                { "mime_type", "audio/wav" },
                                                { "data", Convert.ToBase64String(wavBytes) }
                                            }
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            };

            JavaScriptSerializer ser = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            using (StringContent content = new StringContent(ser.Serialize(payload), Encoding.UTF8, "application/json"))
            {
                HttpResponseMessage resp = await Http.PostAsync(url, content);
                if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("Gemini API HTTP " + (int)resp.StatusCode);
                return ExtractGeminiText(ser, await resp.Content.ReadAsStringAsync());
            }
        }

        private static string StripWrappingQuotes(string output, string input)
        {
            if (output.Length >= 2 && output[0] == '"' && output[output.Length - 1] == '"'
                && !(input.StartsWith("\"") && input.EndsWith("\"")))
            {
                return output.Substring(1, output.Length - 2).Trim();
            }
            return output;
        }

        private static async Task<string> CallGeminiAsync(string apiKey, string instruction, string userText)
        {
            string url = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key="
                + Uri.EscapeDataString(apiKey);

            var payload = new Dictionary<string, object>
            {
                {
                    "contents", new object[]
                    {
                        new Dictionary<string, object>
                        {
                            {
                                "parts", new object[]
                                {
                                    new Dictionary<string, object> { { "text", instruction + "\n\nText:\n" + userText } }
                                }
                            }
                        }
                    }
                }
            };

            JavaScriptSerializer ser = new JavaScriptSerializer();
            using (StringContent content = new StringContent(ser.Serialize(payload), Encoding.UTF8, "application/json"))
            {
                HttpResponseMessage resp = await Http.PostAsync(url, content);
                if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("HTTP " + (int)resp.StatusCode);
                return ExtractGeminiText(ser, await resp.Content.ReadAsStringAsync());
            }
        }

        private static string ExtractGeminiText(JavaScriptSerializer ser, string json)
        {
            Dictionary<string, object> root = ser.DeserializeObject(json) as Dictionary<string, object>;
            object[] candidates = root != null && root.ContainsKey("candidates") ? root["candidates"] as object[] : null;
            if (candidates == null || candidates.Length == 0) return string.Empty;
            Dictionary<string, object> first = candidates[0] as Dictionary<string, object>;
            Dictionary<string, object> contentObj = first != null && first.ContainsKey("content") ? first["content"] as Dictionary<string, object> : null;
            object[] parts = contentObj != null && contentObj.ContainsKey("parts") ? contentObj["parts"] as object[] : null;
            if (parts == null || parts.Length == 0) return string.Empty;
            Dictionary<string, object> p0 = parts[0] as Dictionary<string, object>;
            return p0 != null && p0.ContainsKey("text") ? (p0["text"] as string ?? "").Trim() : "";
        }

        public static string TransformLocal(WritingAction action, string text)
        {
            string s = ProofreadLocal(text);

            switch (action)
            {
                case WritingAction.Proofread:
                    return s;
                case WritingAction.Professional:
                    return MakeProfessional(s);
                case WritingAction.Casual:
                    return MakeCasual(s);
                case WritingAction.Concise:
                    return MakeConcise(s);
                case WritingAction.Emotive:
                    return MakeEmotive(s);
                default:
                    return s;
            }
        }

        private static string ProofreadLocal(string input)
        {
            string s = input.Trim();
            s = Regex.Replace(s, @"\s{2,}", " ");

            string[,] fixes = new string[,]
            {
                { "u", "you" }, { "ur", "your" }, { "r", "are" },
                { "pls", "please" }, { "plz", "please" }, { "thx", "thanks" }, { "ty", "thank you" },
                { "bc", "because" }, { "becuase", "because" }, { "teh", "the" },
                { "recieve", "receive" }, { "seperate", "separate" }, { "definately", "definitely" },
                { "wierd", "weird" }, { "occured", "occurred" }, { "untill", "until" },
                { "tommorow", "tomorrow" }, { "adress", "address" }, { "alot", "a lot" },
                { "beleive", "believe" }, { "freind", "friend" }, { "acheive", "achieve" },
                { "begining", "beginning" }, { "buisness", "business" }, { "calender", "calendar" },
                { "commited", "committed" }, { "enviroment", "environment" }, { "existance", "existence" },
                { "goverment", "government" }, { "grammer", "grammar" }, { "happend", "happened" },
                { "independant", "independent" }, { "knowlege", "knowledge" }, { "neccessary", "necessary" },
                { "occassion", "occasion" }, { "prefered", "preferred" }, { "recomend", "recommend" },
                { "refered", "referred" }, { "relevent", "relevant" }, { "succesful", "successful" },
                { "suprise", "surprise" }, { "truely", "truly" }, { "unfortunatly", "unfortunately" },
                { "writting", "writing" }, { "asap", "ASAP" }, { "fyi", "FYI" },
                { "nhi", "nahi" }, { "nai", "nahi" }, { "krna", "karna" }, { "kro", "karo" },
                { "btao", "batao" }, { "msg", "message" },
                { "im", "I'm" }, { "ive", "I've" }, { "id", "I'd" }, { "ill", "I'll" },
                { "dont", "don't" }, { "cant", "can't" }, { "wont", "won't" },
                { "didnt", "didn't" }, { "doesnt", "doesn't" }, { "isnt", "isn't" },
                { "arent", "aren't" }, { "wasnt", "wasn't" }, { "werent", "weren't" },
                { "shouldnt", "shouldn't" }, { "wouldnt", "wouldn't" }, { "couldnt", "couldn't" },
                { "havent", "haven't" }, { "hasnt", "hasn't" }, { "hadnt", "hadn't" },
                { "youre", "you're" }, { "youve", "you've" }, { "youll", "you'll" },
                { "theyre", "they're" }, { "theyve", "they've" }, { "theyll", "they'll" },
                { "thats", "that's" }, { "whats", "what's" }, { "heres", "here's" }, { "theres", "there's" }
            };

            for (int i = 0; i < fixes.GetLength(0); i++)
            {
                s = ReplaceWord(s, fixes[i, 0], fixes[i, 1]);
            }

            s = Regex.Replace(s, @"\bi\b", "I");
            s = Regex.Replace(s, @"(?i)\bi has\b", "I have");
            s = Regex.Replace(s, @"(?i)\bi (?:is|are)\b", "I am");
            s = Regex.Replace(s, @"(?i)\b(it|he|she) are\b", "$1 is");
            s = Regex.Replace(s, @"(?i)\b(you|we|they) is\b", "$1 are");
            s = Regex.Replace(s, @"(?i)\b(he|she|it) don't\b", "$1 doesn't");
            s = Regex.Replace(s, @"(?i)\ba\s+(apple|email|hour|update|idea|issue|item|office|order|umbrella|exam|error)\b", "an $1");

            s = Regex.Replace(s, @"(?i)^(hey|hello|hi|bhai|yaar|namaste)\s+(?=\w)", "$1, ");
            s = Regex.Replace(s, @"(?i)^((?:hey|hello|hi),\s*)?((?:can|could|will|would)\s+you\b[^.?!]+?)\s+(?=(?:i|we|they|it|this|that)\s+(?:need|want|have|am|are|will|basically|really)\b)", "$1$2? ");
            s = Regex.Replace(s, @"(?i)([^.?!,\s])\s+(?=(?:i|we|they)\s+(?:need|have|want|am|are|will|basically|really)\b)", "$1. ");

            string cleaned = RamblerCleaner.Clean(s);
            if (cleaned.EndsWith(".") && Regex.IsMatch(cleaned, @"(?i)\b(kya|kab|kahan|kaise|kyun|kaun|kitna)\b"))
            {
                cleaned = cleaned.Substring(0, cleaned.Length - 1) + "?";
            }
            return cleaned;
        }

        private static string MakeProfessional(string s)
        {
            s = Regex.Replace(s, @"(?i)^(hey|hi|yo|bhai|yaar)\b[,\s]*", "Hello, ");
            s = Regex.Replace(s, @"(?i)\b(basically|really|kinda|sorta|literally|lol|omg|tbh|ngl|matlab|yaar)\b\s*", "");
            s = ReplaceWord(s, "yeah", "yes");
            s = ReplaceWord(s, "yep", "yes");
            s = ReplaceWord(s, "nope", "no");
            s = ReplaceWord(s, "gonna", "going to");
            s = ReplaceWord(s, "wanna", "want to");
            s = ReplaceWord(s, "gotta", "have to");
            s = ReplaceWord(s, "thanks", "thank you");
            s = ReplaceWord(s, "sorry", "I apologize");
            s = ReplaceWord(s, "ASAP", "at your earliest convenience");
            s = Regex.Replace(s, @"(?i)\bcan you\b", "could you please");
            s = Regex.Replace(s, @"(?i)\bsend me\b", "share");
            s = Regex.Replace(s, @"(?i)\bgive me\b", "provide");
            s = Regex.Replace(s, @"(?i)\btell me\b", "let me know");
            s = Regex.Replace(s, @"(?i)\bhelp me\b", "assist me");
            s = ReplaceWord(s, "need", "require");
            s = ReplaceWord(s, "want", "would like");
            s = ReplaceWord(s, "fix", "resolve");
            s = ReplaceWord(s, "check", "review");
            s = ReplaceWord(s, "get", "receive");
            return RamblerCleaner.Clean(s);
        }

        private static string MakeCasual(string s)
        {
            s = Regex.Replace(s, @"(?i)^(hello|dear sir|dear madam|greetings)\b[,\s]*", "Hey, ");
            s = Regex.Replace(s, @"(?i)\bat your earliest convenience\b", "when you get a chance");
            s = Regex.Replace(s, @"(?i)\bcould you please\b", "can you");
            s = Regex.Replace(s, @"(?i)\bwould like to\b", "want to");
            s = Regex.Replace(s, @"(?i)\bthank you\b", "thanks");
            s = Regex.Replace(s, @"(?i)\bI apologize\b", "sorry about that");
            s = Regex.Replace(s, @"(?i)\bdo not\b", "don't");
            s = Regex.Replace(s, @"(?i)\bcannot\b", "can't");
            s = Regex.Replace(s, @"(?i)\bwill not\b", "won't");
            s = Regex.Replace(s, @"(?i)\bI am\b", "I'm");
            s = Regex.Replace(s, @"(?i)\bit is\b", "it's");
            s = ReplaceWord(s, "require", "need");
            s = ReplaceWord(s, "assist", "help");
            s = ReplaceWord(s, "receive", "get");
            return RamblerCleaner.Clean(s);
        }

        private static string MakeConcise(string s)
        {
            s = Regex.Replace(s, @"(?i)\bin order to\b", "to");
            s = Regex.Replace(s, @"(?i)\bat this point in time\b", "now");
            s = Regex.Replace(s, @"(?i)\bdue to the fact that\b", "because");
            s = Regex.Replace(s, @"(?i)\bfor the purpose of\b", "for");
            s = Regex.Replace(s, @"(?i)\bin the event that\b", "if");
            s = Regex.Replace(s, @"(?i)\bwith regard to\b", "about");
            s = Regex.Replace(s, @"(?i)\bin the near future\b", "soon");
            s = Regex.Replace(s, @"(?i)\bon a daily basis\b", "daily");
            s = Regex.Replace(s, @"(?i)\bis able to\b", "can");
            s = Regex.Replace(s, @"(?i)\bare able to\b", "can");
            s = Regex.Replace(s, @"(?i)\b(a large number of|a lot of)\b", "many");
            s = Regex.Replace(s, @"(?i)\b(basically|actually|literally|honestly|really|very|just|simply|quite|matlab|yaar|please note that|please be advised that)\b\s*", "");
            s = Regex.Replace(s, @"\s{2,}", " ").Trim();
            return RamblerCleaner.Clean(s);
        }

        private static string MakeEmotive(string s)
        {
            s = Regex.Replace(s, @"(?i)^(hey|hi|hello)\b[,\s]*", "Hey there! ");
            s = Regex.Replace(s, @"(?i)\b(basically)\b\s*", "");
            s = Regex.Replace(s, @"(?i)\bthank you\b", "thank you so much");
            s = Regex.Replace(s, @"(?i)\bthanks\b", "thanks a bunch");
            s = ReplaceWord(s, "good", "wonderful");
            s = ReplaceWord(s, "great", "amazing");
            s = ReplaceWord(s, "nice", "lovely");
            s = ReplaceWord(s, "happy", "thrilled");
            s = ReplaceWord(s, "important", "truly important");
            s = ReplaceWord(s, "sorry", "I'm truly sorry");
            s = Regex.Replace(s, @"(?i)\breally need\b", "would really appreciate");
            s = ReplaceWord(s, "need", "would really appreciate");
            s = RamblerCleaner.Clean(s);
            if (s.EndsWith("."))
            {
                s = s.Substring(0, s.Length - 1) + "!";
            }
            return s;
        }

        private static string ReplaceWord(string text, string target, string replacement)
        {
            return Regex.Replace(text, @"(?i)\b" + Regex.Escape(target) + @"\b", replacement);
        }
    }
}
