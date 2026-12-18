using System;
using System.Collections.Generic;

namespace LangSwitchGuard
{
    public static class GibberishDetector
    {
        private static readonly Dictionary<int, char> VkToEn = new Dictionary<int, char>
        {
            { 0x51, 'q' }, { 0x57, 'w' }, { 0x45, 'e' }, { 0x52, 'r' }, { 0x54, 't' },
            { 0x59, 'y' }, { 0x55, 'u' }, { 0x49, 'i' }, { 0x4F, 'o' }, { 0x50, 'p' },
            { 0x41, 'a' }, { 0x53, 's' }, { 0x44, 'd' }, { 0x46, 'f' }, { 0x47, 'g' },
            { 0x48, 'h' }, { 0x4A, 'j' }, { 0x4B, 'k' }, { 0x4C, 'l' }, { 0xBA, ';' },
            { 0xDE, '\'' },
            { 0x5A, 'z' }, { 0x58, 'x' }, { 0x43, 'c' }, { 0x56, 'v' }, { 0x42, 'b' },
            { 0x4E, 'n' }, { 0x4D, 'm' }, { 0xBC, ',' }, { 0xBE, '.' }, { 0xBF, '/' }
        };

        private static readonly Dictionary<int, char> VkToHe = new Dictionary<int, char>
        {
            { 0x51, '/' }, { 0x57, '\'' }, { 0x45, 'ק' }, { 0x52, 'ר' }, { 0x54, 'א' },
            { 0x59, 'ט' }, { 0x55, 'ו' }, { 0x49, 'ן' }, { 0x4F, 'ם' }, { 0x50, 'פ' },
            { 0x41, 'ש' }, { 0x53, 'ד' }, { 0x44, 'ג' }, { 0x46, 'כ' }, { 0x47, 'ע' },
            { 0x48, 'י' }, { 0x4A, 'ח' }, { 0x4B, 'ל' }, { 0x4C, 'ך' }, { 0xBA, 'ף' },
            { 0xDE, ',' },
            { 0x5A, 'ז' }, { 0x58, 'ס' }, { 0x43, 'ב' }, { 0x56, 'ה' }, { 0x42, 'נ' },
            { 0x4E, 'מ' }, { 0x4D, 'צ' }, { 0xBC, 'ת' }, { 0xBE, 'ץ' }, { 0xBF, '.' }
        };

        private static readonly HashSet<string> CommonEnglishWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "are", "but", "not", "you", "all", "can", "had", "her", "was", "one", "our", "out",
            "day", "get", "has", "him", "his", "how", "man", "new", "now", "old", "see", "two", "way", "who", "boy",
            "did", "its", "let", "put", "say", "she", "too", "use", "yes", "hey", "bye", "why", "got", "run", "set",
            "add", "fix", "try", "ask", "big", "end", "far", "few", "fun", "job", "lot", "may", "own", "pay", "red",
            "top", "win", "bad", "car", "cut", "eat", "eye", "fly", "hot", "key", "law", "low", "map", "off", "oil",
            "per", "pro", "raw", "row", "sea", "sit", "six", "ten", "via", "war", "yet",
            "that", "with", "have", "this", "will", "your", "from", "they", "know", "want", "been", "good", "much",
            "some", "time", "very", "when", "come", "here", "just", "like", "long", "make", "many", "more", "only",
            "over", "such", "take", "than", "them", "well", "were", "what", "work", "year", "also", "back", "call",
            "down", "even", "find", "give", "hand", "help", "high", "home", "keep", "last", "left", "life", "line",
            "list", "live", "look", "made", "main", "mean", "mode", "most", "move", "must", "name", "need", "next",
            "nice", "open", "part", "play", "post", "read", "real", "same", "save", "send", "show", "side", "size",
            "soon", "stop", "sure", "talk", "tell", "test", "text", "then", "true", "turn", "type", "used", "user",
            "wait", "week", "word", "yeah", "okay", "cool", "done", "file", "code", "data", "link", "mail", "page",
            "path", "port", "root", "sync", "task", "team", "tool", "tree", "view", "void", "else", "elif", "func",
            "bool", "char", "byte", "null", "self", "this", "auto", "case", "enum", "goto", "long", "uint",
            "hello", "world", "about", "after", "again", "being", "below", "could", "every", "first", "found",
            "great", "house", "large", "learn", "never", "other", "place", "plant", "point", "right", "small",
            "sound", "spell", "still", "study", "their", "there", "these", "thing", "think", "three", "water",
            "where", "which", "while", "would", "write", "check", "click", "close", "count", "debug", "email",
            "error", "false", "field", "focus", "frame", "group", "guard", "image", "index", "input", "issue",
            "label", "layer", "level", "local", "login", "match", "media", "merge", "model", "mouse", "music",
            "notes", "order", "panel", "parse", "patch", "pause", "phone", "pixel", "plain", "power", "press",
            "price", "print", "proxy", "query", "queue", "quick", "radio", "range", "ratio", "react", "ready",
            "reply", "reset", "route", "scale", "scene", "scope", "score", "setup", "share", "sheet", "shell",
            "shift", "short", "shown", "since", "skill", "sleep", "slice", "slide", "smart", "smoke", "solid",
            "solve", "sorry", "space", "speak", "speed", "spend", "split", "stack", "stage", "stand", "start",
            "state", "steam", "steel", "steps", "stick", "stock", "stone", "store", "story", "strip", "style",
            "super", "sweet", "swing", "table", "taken", "taste", "teach", "thank", "thanks", "theme", "throw",
            "tight", "timer", "title", "today", "token", "topic", "total", "touch", "trace", "track", "trade",
            "train", "trash", "treat", "trend", "trial", "trick", "tried", "tries", "truck", "truly", "trust",
            "truth", "twice", "under", "union", "unity", "until", "upper", "urban", "usage", "usual", "valid",
            "value", "video", "visit", "vital", "voice", "watch", "wheel", "white", "whole", "whose", "woman",
            "women", "works", "worry", "worse", "worst", "worth", "wrong", "wrote", "yield", "young", "youth",
            "please", "google", "github", "python", "chrome", "window", "windows", "screen", "button", "search",
            "system", "server", "client", "script", "string", "number", "object", "return", "import", "export",
            "public", "static", "struct", "switch", "change", "create", "delete", "update", "select", "insert",
            "remove", "config", "status", "result", "should", "really", "always", "before", "better", "called",
            "cannot", "coming", "course", "enough", "family", "friend", "future", "happen", "having", "inside",
            "little", "making", "matter", "member", "memory", "minute", "moment", "mother", "moving", "myself",
            "needed", "office", "online", "option", "people", "person", "pretty", "reason", "second", "simple",
            "single", "social", "someone", "though", "toward", "trying", "turned", "unless", "useful", "wanted",
            "within", "without",
            "go", "hi", "ok", "no", "is", "it", "in", "of", "to", "we", "he", "me", "my", "do", "so", "on", "or",
            "if", "up", "by", "as", "at", "an", "be", "us", "am",
            "tbh", "lol", "idk", "omg", "wtf", "brb", "afk", "pls", "thx", "bro", "git", "npm", "src", "dev",
            "app", "api", "css", "html", "sql", "xml", "pdf", "png", "jpg", "exe", "dll", "url", "ssh", "tcp",
            "udp", "cpu", "gpu", "ram", "ssd", "usb", "cmd", "pwd", "dir", "cls", "env", "var", "int", "str",
            "obj", "arr", "num", "val", "err", "res", "req", "msg", "cfg", "ctx", "ptr", "len", "idx", "min",
            "max", "avg", "sum", "cnt", "tmp", "buf", "fmt", "log", "dbg", "tst", "pkg", "mod", "lib", "bin",
            "doc", "ref", "def", "csc", "vim", "zsh", "awk", "sed", "grep", "sudo", "bash", "json", "yaml",
            "http", "https", "www", "com", "org", "net", "ctrl", "alt"
        };

        private static readonly HashSet<string> CommonHebrewWords = new HashSet<string>
        {
            "שלום", "תודה", "בסדר", "סבבה", "יאללה", "אחלה", "מעולה", "מגניב", "סליחה", "בבקשה",
            "מה", "מי", "איפה", "מתי", "למה", "איך", "כמה", "כן", "לא", "אולי", "בטח", "כמובן",
            "אני", "אתה", "את", "הוא", "היא", "אנחנו", "אתם", "אתן", "הם", "הן",
            "זה", "זאת", "אלה", "אלו", "של", "על", "עם", "אל", "מן", "כי", "אם", "או", "גם", "רק",
            "עוד", "כבר", "פה", "שם", "כאן", "עכשיו", "היום", "מחר", "אתמול", "רגע", "שנייה", "דקה",
            "קורה", "אחי", "אחותי", "חבר", "בוקר", "טוב", "ערב", "לילה", "צהריים",
            "אפשר", "צריך", "צריכה", "רוצה", "יכול", "יכולה", "יודע", "יודעת", "חושב", "חושבת",
            "אומר", "עושה", "הולך", "הולכת", "רואה", "שומע", "מדבר", "כותב", "קורא", "עובד", "לומד",
            "אוהב", "אוהבת", "שמח", "גדול", "קטן", "חדש", "ישן", "יפה", "הרבה", "קצת", "מאוד",
            "בכלל", "ממש", "לגמרי", "בדיוק", "נכון", "טעות", "בעיה", "פתרון", "שאלה", "תשובה",
            "דוגמה", "עבודה", "בית", "זמן", "יום", "שבוע", "חודש", "שנה", "שעה",
            "לעשות", "ללכת", "לבוא", "לראות", "לדבר", "לכתוב", "לקרוא", "לעבוד", "לדעת", "לתת", "לקחת",
            "להיות", "להגיד", "לשלוח", "לבדוק", "להחליף", "להפעיל", "לסגור", "לפתוח", "לנסות",
            "שלך", "שלי", "שלו", "שלה", "שלנו", "שלהם", "איתך", "איתי", "איתו", "איתה",
            "אליך", "אלי", "אליו", "אליה", "ממך", "ממני", "ממנו", "ממנה",
            "היה", "הייתה", "היו", "יהיה", "תהיה", "יהיו", "אין", "יש", "הכל", "כולם", "כלום", "משהו", "מישהו",
            "אחד", "אחת", "שניים", "שתיים", "שלוש", "ארבע", "חמש", "שש", "שבע", "שמונה", "תשע", "עשר",
            "מחשב", "מקלדת", "מסך", "תוכנה", "תוסף", "שפה", "עברית", "אנגלית", "צליל", "התראה"
        };

        private static readonly HashSet<string> CommonEnglishBigrams = new HashSet<string>
        {
            "th", "he", "in", "er", "an", "re", "on", "at", "en", "nd", "ti", "es", "or", "te", "of", "ed",
            "is", "it", "al", "ar", "st", "to", "nt", "ng", "se", "ha", "as", "ou", "io", "le", "ve", "co",
            "me", "de", "hi", "ri", "ro", "ic", "ne", "ea", "ra", "ce", "li", "ch", "ll", "be", "ma", "si",
            "om", "ur", "ca", "el", "ta", "la", "ns", "di", "fo", "ho", "pe", "ec", "pr", "no", "ct", "us",
            "ac", "ot", "il", "tr", "ly", "nc", "et", "ut", "ss", "so", "rs", "un", "lo", "wa", "ge", "ie",
            "wh", "ee", "wi", "em", "ad", "ol", "rt", "po", "we", "na", "ul", "ni", "ts", "mo", "ow", "pa",
            "im", "mi", "ai", "sh", "ir", "su", "id", "os", "iv", "ia", "am", "fi", "ci", "vi", "pl", "ig",
            "tu", "ev", "ld", "ry", "mp", "fe", "bl", "ab", "gh", "ty", "op", "wo", "sa", "ay", "ex", "oo",
            "qu", "ck", "ph", "br", "cr", "dr", "fr", "gr", "cl", "fl", "gl", "sl", "sp", "sk", "sm", "sn",
            "sw", "tw", "wr", "kn", "ke", "ki", "ko", "do", "go", "ok", "oo", "yo", "ye", "ju", "my", "by"
        };

        private static readonly HashSet<string> RareOrImpossibleEnglishBigrams = new HashSet<string>
        {
            "bk", "bq", "bx", "bz", "cb", "cf", "cg", "cj", "cm", "cn", "cp", "cv", "cw", "cx", "cz",
            "dk", "dq", "dx", "dz", "fb", "fc", "fd", "fg", "fh", "fj", "fk", "fm", "fn", "fp", "fq",
            "fv", "fw", "fx", "fz", "gb", "gc", "gd", "gf", "gj", "gk", "gp", "gq", "gv", "gw", "gx",
            "gz", "hb", "hc", "hd", "hf", "hg", "hh", "hj", "hk", "hp", "hq", "hv", "hx", "hz", "jb",
            "jc", "jd", "jf", "jg", "jh", "jj", "jk", "jl", "jm", "jn", "jp", "jq", "jr", "js", "jt",
            "jv", "jw", "jx", "jz", "kb", "kc", "kd", "kf", "kg", "kj", "kk", "km", "kp", "kq", "kt",
            "kv", "kx", "kz", "lq", "lx", "lz", "mg", "mj", "mk", "mq", "mv", "mx", "mz", "nb", "nj",
            "nq", "nv", "nx", "nz", "pb", "pd", "pf", "pg", "pj", "pk", "pm", "pq", "pv", "pw", "px",
            "pz", "qa", "qb", "qc", "qd", "qe", "qf", "qg", "qh", "qi", "qj", "qk", "ql", "qm", "qn",
            "qo", "qp", "qq", "qr", "qs", "qt", "qv", "qw", "qx", "qy", "qz", "rq", "rx", "rz", "sb",
            "sd", "sf", "sg", "sj", "sq", "sv", "sx", "sz", "tb", "td", "tf", "tg", "tj", "tk", "tq",
            "tv", "tx", "tz", "vb", "vc", "vd", "vf", "vg", "vh", "vj", "vk", "vl", "vm", "vn", "vp",
            "vq", "vr", "vs", "vt", "vv", "vw", "vx", "vz", "wb", "wc", "wd", "wf", "wg", "wj", "wk",
            "wm", "wp", "wq", "wv", "ww", "wx", "wz", "xb", "xd", "xf", "xg", "xh", "xj", "xk", "xl",
            "xm", "xn", "xq", "xr", "xs", "xv", "xw", "xx", "xz", "yj", "yk", "yq", "yv", "yx", "yz",
            "zb", "zc", "zd", "zf", "zg", "zh", "zj", "zk", "zm", "zn", "zp", "zq", "zr", "zs", "zt",
            "zv", "zw", "zx"
        };

        public static bool IsMappedKey(int vk)
        {
            return VkToEn.ContainsKey(vk);
        }

        public static bool IsWrongLayoutGibberish(List<int> vks, string activeLangCode, bool isWordEnd)
        {
            if (vks == null || vks.Count < 2) return false;
            if (!isWordEnd && vks.Count < 4) return false;
            if (activeLangCode != "HE" && activeLangCode != "EN") return false;

            char[] enChars = new char[vks.Count];
            char[] heChars = new char[vks.Count];
            for (int i = 0; i < vks.Count; i++)
            {
                char en, he;
                if (!VkToEn.TryGetValue(vks[i], out en) || !VkToHe.TryGetValue(vks[i], out he))
                {
                    return false;
                }
                enChars[i] = en;
                heChars[i] = he;
            }

            string enWord = new string(enChars);
            string heWord = new string(heChars);

            if (activeLangCode == "HE")
            {
                return LooksLikeEnglishTypedInHebrew(enWord, heWord, isWordEnd);
            }
            else
            {
                return LooksLikeHebrewTypedInEnglish(enWord, heWord, isWordEnd);
            }
        }

        private static bool LooksLikeEnglishTypedInHebrew(string enWord, string heWord, bool isWordEnd)
        {
            if (CommonHebrewWords.Contains(heWord)) return false;
            if (!IsPlausibleEnglishShape(enWord)) return false;

            bool hasHardHeViolation = HasHardHebrewViolation(heWord, isWordEnd);

            if (!isWordEnd)
            {
                if (!hasHardHeViolation) return false;
                return HasEnglishVowel(enWord) && CountRareEnglishBigrams(enWord) == 0 && EnglishBigramRatio(enWord) >= 0.45;
            }

            if (CommonEnglishWords.Contains(enWord))
            {
                if (enWord.Length <= 2) return hasHardHeViolation;
                if (enWord.Length == 3)
                {
                    return hasHardHeViolation || enWord == "the" || enWord == "and" || enWord == "you" || enWord == "for" || enWord == "are" || enWord == "yes" || enWord == "hey" || enWord == "how" || enWord == "who" || enWord == "why" || enWord == "not" || enWord == "but" || enWord == "can";
                }
                return true;
            }

            if (enWord.Length >= 4 && hasHardHeViolation)
            {
                return HasEnglishVowel(enWord) && CountRareEnglishBigrams(enWord) == 0 && EnglishBigramRatio(enWord) >= 0.50;
            }

            return false;
        }

        private static bool LooksLikeHebrewTypedInEnglish(string enWord, string heWord, bool isWordEnd)
        {
            if (CommonEnglishWords.Contains(enWord)) return false;
            if (!IsValidHebrewWord(heWord, isWordEnd)) return false;

            bool hasEnMidPunctuation = HasEnglishMidOrLeadingPunctuation(enWord);

            if (isWordEnd && CommonHebrewWords.Contains(heWord))
            {
                if (heWord.Length == 2)
                {
                    return hasEnMidPunctuation || CountRareEnglishBigrams(enWord) >= 1;
                }
                return true;
            }

            int rareEnBigrams = CountRareEnglishBigrams(enWord);
            bool hasEnVowel = HasEnglishVowel(enWord);
            double enBigramScore = EnglishBigramRatio(enWord);

            if (!isWordEnd)
            {
                if (hasEnMidPunctuation && heWord.Length >= 4) return true;
                if (CommonHebrewWords.Contains(heWord)) return true;
                if (!hasEnVowel && rareEnBigrams >= 1) return true;
                if (rareEnBigrams >= 2 && enBigramScore <= 0.25) return true;
                return false;
            }

            if (hasEnMidPunctuation && heWord.Length >= 3)
            {
                if (IsNormalEnglishWithTrailingPunct(enWord)) return false;
                return true;
            }

            if (heWord.Length >= 4)
            {
                if (!hasEnVowel && rareEnBigrams >= 1) return true;
                if (rareEnBigrams >= 2 && enBigramScore <= 0.30) return true;
            }

            return false;
        }

        private static bool HasHardHebrewViolation(string heWord, bool isWordEnd)
        {
            for (int i = 0; i < heWord.Length; i++)
            {
                char c = heWord[i];
                bool isLast = (i == heWord.Length - 1);
                if (IsHebrewFinalLetter(c) && (i == 0 || !isLast)) return true;
                if (c == '/') return true;
                if (c == '\'' && i == 0) return true;
                if (c == ',' && !isLast) return true;
            }
            return false;
        }

        private static bool IsValidHebrewWord(string heWord, bool isWordEnd)
        {
            if (heWord.Length < 2) return false;
            for (int i = 0; i < heWord.Length; i++)
            {
                char c = heWord[i];
                if (c < 'א' || c > 'ת') return false;
                if (IsHebrewFinalLetter(c) && (i == 0 || i < heWord.Length - 1)) return false;
            }
            return true;
        }

        private static bool IsHebrewFinalLetter(char c)
        {
            return c == 'ך' || c == 'ם' || c == 'ן' || c == 'ף' || c == 'ץ';
        }

        private static bool IsPlausibleEnglishShape(string enWord)
        {
            int apostrophes = 0;
            for (int i = 0; i < enWord.Length; i++)
            {
                char c = enWord[i];
                if (c >= 'a' && c <= 'z') continue;
                if (c == '\'' && i > 0 && i < enWord.Length - 1 && apostrophes == 0)
                {
                    apostrophes++;
                    continue;
                }
                return false;
            }
            return true;
        }

        private static bool HasEnglishMidOrLeadingPunctuation(string enWord)
        {
            for (int i = 0; i < enWord.Length; i++)
            {
                char c = enWord[i];
                if (c == ',' || c == ';' || c == '.')
                {
                    if (i < enWord.Length - 1) return true;
                    if (c == ';' || c == ',') return !IsNormalEnglishWithTrailingPunct(enWord);
                }
            }
            return false;
        }

        private static bool IsNormalEnglishWithTrailingPunct(string enWord)
        {
            if (enWord.Length < 2) return false;
            char last = enWord[enWord.Length - 1];
            if (last != ',' && last != ';' && last != '.') return false;

            string stem = enWord.Substring(0, enWord.Length - 1);
            if (!IsPlausibleEnglishShape(stem)) return false;
            if (CommonEnglishWords.Contains(stem)) return true;
            return HasEnglishVowel(stem) && CountRareEnglishBigrams(stem) == 0 && EnglishBigramRatio(stem) >= 0.45;
        }

        private static bool HasEnglishVowel(string word)
        {
            for (int i = 0; i < word.Length; i++)
            {
                char c = word[i];
                if (c == 'a' || c == 'e' || c == 'i' || c == 'o' || c == 'u' || c == 'y') return true;
            }
            return false;
        }

        private static int CountRareEnglishBigrams(string word)
        {
            int count = 0;
            for (int i = 0; i < word.Length - 1; i++)
            {
                char a = word[i];
                char b = word[i + 1];
                if (a < 'a' || a > 'z' || b < 'a' || b > 'z') continue;
                string bg = new string(new[] { a, b });
                if (RareOrImpossibleEnglishBigrams.Contains(bg)) count++;
            }
            return count;
        }

        private static double EnglishBigramRatio(string word)
        {
            int total = 0;
            int good = 0;
            for (int i = 0; i < word.Length - 1; i++)
            {
                char a = word[i];
                char b = word[i + 1];
                if (a < 'a' || a > 'z' || b < 'a' || b > 'z') continue;
                total++;
                string bg = new string(new[] { a, b });
                if (CommonEnglishBigrams.Contains(bg)) good++;
            }
            if (total == 0) return 0.0;
            return (double)good / total;
        }
    }
}
