using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace ArmyGrowth
{
    /// <summary>
    /// Where the Arena talks to: Firebase project gopinath-apps (Realtime Database REST + Identity Toolkit
    /// anonymous sign-in), or the local emulators for tests (-ag-emulator).
    /// The web API key is public by design (it only identifies the project); access is controlled by the
    /// database rules (scripts/rules/gen-block.mjs).
    /// </summary>
    public sealed class OnlineConfig
    {
        public const string ProjectApiKey = "AIzaSyAAfa2HyBS5G2Jduael4xCK-Dx2QNncWms";
        public const string ProjectDatabase = "https://gopinath-apps-default-rtdb.asia-southeast1.firebasedatabase.app";

        public string ApiKey;
        public string DatabaseUrl;   // no trailing slash
        public string Namespace;     // emulator only (?ns=)
        public string AuthBase;      // identitytoolkit / securetoken host prefix
        public bool Emulator;

        public static OnlineConfig Live => new OnlineConfig
        {
            ApiKey = ProjectApiKey, DatabaseUrl = ProjectDatabase, AuthBase = "https://", Emulator = false
        };

        /// <summary>
        /// Firebase emulators, demo project. <paramref name="host"/> is "HOST" (database 9000, auth 9099) or
        /// "HOST:DBPORT:AUTHPORT" when those ports are taken.
        /// </summary>
        public static OnlineConfig Local(string host = "127.0.0.1", string project = "demo-army-growth")
        {
            var parts = (host ?? "127.0.0.1").Split(':');
            string h = parts[0], db = parts.Length > 1 ? parts[1] : "9000", auth = parts.Length > 2 ? parts[2] : "9099";
            return new OnlineConfig
            {
                ApiKey = "demo-key", DatabaseUrl = $"http://{h}:{db}", Namespace = project + "-default-rtdb",
                AuthBase = $"http://{h}:{auth}/", Emulator = true
            };
        }

        public string SignUpUrl => AuthBase + "identitytoolkit.googleapis.com/v1/accounts:signUp?key=" + ApiKey;
        public string RefreshUrl => AuthBase + "securetoken.googleapis.com/v1/token?key=" + ApiKey;

        public string Url(string path, string idToken, string query = null)
        {
            var sb = new StringBuilder(DatabaseUrl).Append('/').Append(path).Append(".json");
            char sep = '?';
            if (!string.IsNullOrEmpty(Namespace)) { sb.Append(sep).Append("ns=").Append(Namespace); sep = '&'; }
            if (!string.IsNullOrEmpty(idToken)) { sb.Append(sep).Append("auth=").Append(idToken); sep = '&'; }
            if (!string.IsNullOrEmpty(query)) sb.Append(sep).Append(query);
            return sb.ToString();
        }
    }

    public struct HttpResult
    {
        public long Status;
        public string Text;
        public string Error;
        /// <summary>The server's Date header (UTC), used to correct the device clock.</summary>
        public DateTime? ServerDate;
        public bool Ok => Status >= 200 && Status < 300;
    }

    /// <summary>Transport seam: UnityWebRequest in the game, a fake in unit tests.</summary>
    public interface IHttp
    {
        void Send(string method, string url, string body, Action<HttpResult> done);
    }

    /// <summary>
    /// UnityWebRequest transport. Finished requests are collected by <see cref="Pump"/>, which the game calls
    /// every frame (GameManager.Update), so callbacks always run on the main thread at a known point.
    /// </summary>
    public sealed class UnityHttp : IHttp
    {
        public int TimeoutSeconds = 15;
        static readonly List<(UnityWebRequest req, Action<HttpResult> done)> pending = new List<(UnityWebRequest, Action<HttpResult>)>();

        public void Send(string method, string url, string body, Action<HttpResult> done)
        {
            UnityWebRequest req = null;
            try
            {
                req = new UnityWebRequest(url, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = TimeoutSeconds };
                if (body != null)
                {
                    req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                    req.SetRequestHeader("Content-Type", "application/json");
                }
                req.SendWebRequest();
            }
            catch (Exception e)
            {
                // e.g. plain http:// refused by the player settings (only the emulators use http)
                req?.Dispose();
                Debug.LogWarning($"[Arena] {method} not sent: {e.Message}");
                done?.Invoke(new HttpResult { Status = 0, Error = e.Message });
                return;
            }
            pending.Add((req, done));
            if (Verbose) Debug.Log($"[Arena] -> {method} {new Uri(url).AbsolutePath}");
        }

        /// <summary>Delivers finished requests. Call once per frame.</summary>
        /// <summary>Logs every request (dev runs with -ag-emulator).</summary>
        public static bool Verbose;

        public static void Pump()
        {
            for (int i = 0; i < pending.Count; i++)
            {
                var (req, done) = pending[i];
                if (!req.isDone) continue;
                pending.RemoveAt(i--);
                var r = new HttpResult { Status = req.responseCode, Text = req.downloadHandler?.text, Error = req.error };
                var date = req.GetResponseHeader("Date");
                if (!string.IsNullOrEmpty(date) && DateTime.TryParse(date, CultureInfo.InvariantCulture,
                        DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)) r.ServerDate = d;
                string method = req.method;
                req.Dispose();
                if (!r.Ok) Debug.LogWarning($"[Arena] {method} {r.Status} {r.Error}");
                done?.Invoke(r);
            }
        }
    }

    /// <summary>
    /// Anonymous Firebase guest over the Identity Toolkit REST API: one guest per install, stored in its own
    /// file (never in the game save, so Reset Progress keeps the same online identity).
    /// </summary>
    public sealed class FirebaseGuest
    {
        [Serializable]
        sealed class Stored { public string uid = ""; public string refresh = ""; }

        readonly OnlineConfig cfg;
        readonly IHttp http;
        readonly string file;
        Stored stored = new Stored();
        string idToken;
        DateTime expiresUtc;

        public string Uid => stored.uid;
        public string IdToken => idToken;
        public bool SignedIn => !string.IsNullOrEmpty(idToken) && DateTime.UtcNow < expiresUtc;

        public FirebaseGuest(OnlineConfig cfg, IHttp http, string file)
        {
            this.cfg = cfg;
            this.http = http;
            this.file = file;
            try { if (file != null && File.Exists(file)) stored = JsonUtility.FromJson<Stored>(File.ReadAllText(file)) ?? new Stored(); }
            catch (Exception) { stored = new Stored(); }
        }

        void Save()
        {
            if (file == null) return;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, JsonUtility.ToJson(stored));
            }
            catch (Exception e) { Debug.LogWarning("[Arena] guest file: " + e.Message); }
        }

        /// <summary>Calls back with null on success or an error text.</summary>
        public void Ensure(Action<string> done)
        {
            if (SignedIn) { done(null); return; }
            if (!string.IsNullOrEmpty(stored.refresh)) Refresh(done);
            else SignUp(done);
        }

        public void ForceRefresh() => idToken = null;

        void SignUp(Action<string> done)
        {
            http.Send("POST", cfg.SignUpUrl, "{\"returnSecureToken\":true}", r =>
            {
                if (!r.Ok) { done(Err("sign-in", r)); return; }
                var o = Json.Parse(r.Text);
                stored.uid = Json.Str(o, "localId");
                stored.refresh = Json.Str(o, "refreshToken");
                idToken = Json.Str(o, "idToken");
                expiresUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, Json.Long(o, "expiresIn", 3600)) - 60);
                Save();
                done(string.IsNullOrEmpty(stored.uid) ? "sign-in: no user id" : null);
            });
        }

        void Refresh(Action<string> done)
        {
            http.Send("POST", cfg.RefreshUrl, Json.Write(new Dictionary<string, object> { { "grant_type", "refresh_token" }, { "refresh_token", stored.refresh } }), r =>
            {
                if (r.Status == 400) { stored.refresh = ""; SignUp(done); return; } // guest removed: start a new one
                if (!r.Ok) { done(Err("refresh", r)); return; }
                var o = Json.Parse(r.Text);
                idToken = Json.Str(o, "id_token");
                stored.refresh = Json.Str(o, "refresh_token", stored.refresh);
                string uid = Json.Str(o, "user_id");
                if (!string.IsNullOrEmpty(uid)) stored.uid = uid;
                expiresUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, Json.Long(o, "expires_in", 3600)) - 60);
                Save();
                done(null);
            });
        }

        static string Err(string what, HttpResult r) => $"{what} failed ({(r.Status == 0 ? "offline" : r.Status.ToString())})";
    }

    /// <summary>Thin Realtime Database REST client (GET / PUT / PATCH with the guest's ID token).</summary>
    public sealed class Rtdb
    {
        readonly OnlineConfig cfg;
        readonly IHttp http;
        readonly FirebaseGuest guest;

        /// <summary>Server clock minus device clock, learned from response Date headers.</summary>
        public TimeSpan ClockOffset { get; private set; }

        public Rtdb(OnlineConfig cfg, IHttp http, FirebaseGuest guest)
        {
            this.cfg = cfg;
            this.http = http;
            this.guest = guest;
        }

        public DateTime UtcNow => DateTime.UtcNow + ClockOffset;

        public void Get(string path, string query, Action<HttpResult, object> done) => Send("GET", path, null, query, done);
        public void Put(string path, object value, Action<HttpResult, object> done) => Send("PUT", path, Json.Write(value), null, done);
        public void Patch(string path, Dictionary<string, object> value, Action<HttpResult, object> done) => Send("PATCH", path, Json.Write(value), null, done);

        void Send(string method, string path, string body, string query, Action<HttpResult, object> done)
        {
            guest.Ensure(err =>
            {
                if (err != null) { done(new HttpResult { Status = 0, Error = err }, null); return; }
                http.Send(method, cfg.Url(path, guest.IdToken, query), body, r =>
                {
                    if (r.ServerDate.HasValue)
                    {
                        var off = r.ServerDate.Value - DateTime.UtcNow;
                        // Only trust big differences (the Date header has 1 s resolution).
                        ClockOffset = Math.Abs(off.TotalSeconds) > 5 ? off : TimeSpan.Zero;
                    }
                    if (r.Status == 401 && r.Text != null && r.Text.Contains("expired")) guest.ForceRefresh();
                    object v = null;
                    if (r.Ok) Json.TryParse(r.Text, out v);
                    done(r, v);
                });
            });
        }

        /// <summary>Query string for orderBy/startAt/endAt/limit (values are JSON encoded).</summary>
        public static string Query(string orderBy, long? startAt = null, long? endAt = null, int limitFirst = 0, int limitLast = 0)
        {
            var parts = new List<string> { "orderBy=" + Uri.EscapeDataString(Json.Write(orderBy)) };
            if (startAt.HasValue) parts.Add("startAt=" + startAt.Value.ToString(CultureInfo.InvariantCulture));
            if (endAt.HasValue) parts.Add("endAt=" + endAt.Value.ToString(CultureInfo.InvariantCulture));
            if (limitFirst > 0) parts.Add("limitToFirst=" + limitFirst.ToString(CultureInfo.InvariantCulture));
            if (limitLast > 0) parts.Add("limitToLast=" + limitLast.ToString(CultureInfo.InvariantCulture));
            return string.Join("&", parts);
        }

        public static readonly Dictionary<string, object> ServerTime = new Dictionary<string, object> { { ".sv", "timestamp" } };
    }
}
