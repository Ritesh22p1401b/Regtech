using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;

/// <summary>Minimal Web Forms browser: cookies, form parsing, browser-like posts. No redirects followed automatically except by Follow.</summary>
sealed class Browser
{
    public static readonly string Base = (Environment.GetEnvironmentVariable("REGUAUDIT_E2E_BASE") ?? "http://localhost:8095").TrimEnd('/');
    readonly HttpClient _http;
    public string Url = "", Body = "", Location;
    public System.Net.Http.Headers.HttpResponseHeaders Headers;
    public System.Net.Http.Headers.HttpContentHeaders ContentHeaders;
    public List<string> SetCookies = new List<string>();
    public int Status;
    public string Name;

    public Browser(string name = "", string userAgent = null)
    {
        Name = name;
        _http = new HttpClient(new HttpClientHandler { CookieContainer = new CookieContainer(), AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(3) };
        if (userAgent != null) _http.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
    }

    Browser Send(string url, IEnumerable<KeyValuePair<string, string>> form, bool follow) =>
        Send(url, form == null ? null : new FormUrlEncodedContent(form), follow);

    Browser Send(string url, HttpContent form, bool follow)
    {
        if (!url.StartsWith("http")) url = Base + url;
        for (var hop = 0; hop < 10; hop++)
        {
            var resp = form == null ? _http.GetAsync(url).Result : _http.PostAsync(url, form).Result;
            Status = (int)resp.StatusCode;
            Body = resp.Content.ReadAsStringAsync().Result;
            Location = resp.Headers.Location?.ToString();
            Headers = resp.Headers;
            ContentHeaders = resp.Content.Headers;
            SetCookies.AddRange(resp.Headers.TryGetValues("Set-Cookie", out var cookies) ? cookies : Array.Empty<string>());
            Url = url;
            if (!follow || Status < 300 || Status > 303 || Location == null) return this;
            url = new Uri(new Uri(url), Location).ToString();
            form = null;
        }
        return this;
    }

    public Browser Get(string url, bool follow = true) => Send(url, (HttpContent)null, follow);

    /// <summary>A response header (response or content headers), or null.</summary>
    public string Header(string name) =>
        Headers != null && Headers.TryGetValues(name, out var v) ? string.Join(", ", v)
        : ContentHeaders != null && ContentHeaders.TryGetValues(name, out var c) ? string.Join(", ", c) : null;

    sealed class Field { public string Name, Kind, Value, Id; public bool Checked, Disabled; public List<(string Value, string Text, bool Selected)> Options; }

    static Dictionary<string, string> Attrs(string tag) =>
        Regex.Matches(tag, "([\\w:-]+)\\s*=\\s*\"([^\"]*)\"").Cast<Match>().GroupBy(m => m.Groups[1].Value.ToLowerInvariant())
            .ToDictionary(g => g.Key, g => WebUtility.HtmlDecode(g.First().Groups[2].Value));

    (List<Field> Fields, Dictionary<string, string> Labels) Parse()
    {
        var fields = new List<(int Pos, Field F)>();
        foreach (Match m in Regex.Matches(Body, "<input\\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var a = Attrs(m.Value);
            if (!a.ContainsKey("name")) continue;
            fields.Add((m.Index, new Field { Name = a["name"], Kind = a.TryGetValue("type", out var t) ? t.ToLowerInvariant() : "text", Value = a.TryGetValue("value", out var v) ? v : "",
                Id = a.TryGetValue("id", out var id) ? id : null, Checked = a.ContainsKey("checked"), Disabled = a.ContainsKey("disabled") }));
        }
        foreach (Match m in Regex.Matches(Body, "(<select\\b[^>]*>)(.*?)</select>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var a = Attrs(m.Groups[1].Value);
            if (!a.ContainsKey("name")) continue;
            var opts = Regex.Matches(m.Groups[2].Value, "(<option\\b[^>]*>)(.*?)</option>", RegexOptions.IgnoreCase | RegexOptions.Singleline).Cast<Match>()
                .Select(o => { var oa = Attrs(o.Groups[1].Value); var text = WebUtility.HtmlDecode(o.Groups[2].Value).Trim(); return (oa.TryGetValue("value", out var ov) ? ov : text, text, oa.ContainsKey("selected")); }).ToList();
            var sel = opts.FirstOrDefault(o => o.Item3);
            fields.Add((m.Index, new Field { Name = a["name"], Kind = "select", Options = opts, Value = sel.Item1 ?? (opts.Count > 0 ? opts[0].Item1 : ""), Disabled = a.ContainsKey("disabled"), Id = a.TryGetValue("id", out var id) ? id : null }));
        }
        foreach (Match m in Regex.Matches(Body, "(<textarea\\b[^>]*>)(.*?)</textarea>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
        {
            var a = Attrs(m.Groups[1].Value);
            if (!a.ContainsKey("name")) continue;
            var value = WebUtility.HtmlDecode(m.Groups[2].Value);
            if (value.StartsWith("\r\n")) value = value.Substring(2); else if (value.StartsWith("\n")) value = value.Substring(1);
            fields.Add((m.Index, new Field { Name = a["name"], Kind = "textarea", Value = value, Disabled = a.ContainsKey("disabled"), Id = a.TryGetValue("id", out var id) ? id : null }));
        }
        var labels = new Dictionary<string, string>();
        foreach (Match m in Regex.Matches(Body, "<label\\b[^>]*for=\"([^\"]*)\"[^>]*>(.*?)</label>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
            labels[m.Groups[1].Value] = WebUtility.HtmlDecode(Regex.Replace(m.Groups[2].Value, "<[^>]+>", "")).Trim();
        return (fields.OrderBy(f => f.Pos).Select(f => f.F).ToList(), labels);
    }

    static bool Match(string name, string key) => name == key || name.EndsWith("$" + key);

    public IReadOnlyList<string> Buttons() => Parse().Fields.Where(f => f.Kind == "submit").Select(f => f.Name + "=" + f.Value).ToList();
    public bool HasButton(string suffixOrRegex) => FindButton(Parse().Fields, suffixOrRegex) != null;
    public string FieldValue(string suffix) => Parse().Fields.FirstOrDefault(f => Match(f.Name, suffix))?.Value;
    public IReadOnlyList<string> OptionTexts(string suffix) => Parse().Fields.First(f => Match(f.Name, suffix)).Options.Select(o => o.Text).ToList();

    static Field FindButton(List<Field> fields, string button) =>
        fields.FirstOrDefault(f => f.Kind == "submit" && !f.Disabled && (button.StartsWith("re:") ? Regex.IsMatch(f.Name + "=" + f.Value, button.Substring(3)) : Match(f.Name, button)));

    /// <summary>
    /// Posts the page form. values: suffix → value ("text:xyz" picks the select option containing xyz).
    /// checks: suffix → bool for a CheckBox, or "label1|label2" (labels contained, case-insensitive) for a CheckBoxList.
    /// Buttons may be "re:pattern" matched against "name=value". Keys may also be "re:pattern" for repeater fields.
    /// </summary>
    /// <summary>Posts the form as multipart/form-data with one file in the file input whose name ends with <paramref name="fileField"/>.</summary>
    public Browser Upload(string button, string fileField, string fileName, byte[] content, Dictionary<string, string> values = null)
    {
        _file = (fileField, fileName, content);
        try { return Post(button, values); }
        finally { _file = null; }
    }

    (string Field, string FileName, byte[] Content)? _file;

    public Browser Post(string button, Dictionary<string, string> values = null, Dictionary<string, object> checks = null, bool follow = true)
    {
        values ??= new Dictionary<string, string>(); checks ??= new Dictionary<string, object>();
        var (fields, labels) = Parse();
        var btn = FindButton(fields, button) ?? throw new Exception($"button not found: {button} on {Url}\n  buttons: {string.Join(", ", Buttons())}");
        bool Hit(string name, string key) => key.StartsWith("re:") ? Regex.IsMatch(name, key.Substring(3)) : Match(name, key);
        var used = new HashSet<string>();
        var data = new List<KeyValuePair<string, string>>();
        foreach (var f in fields)
        {
            if (f.Disabled || f.Kind is "submit" or "button" or "image" or "reset" or "file") continue;
            if (f.Kind == "select" && f.Options.Count == 0) continue;   // browsers submit nothing for an empty select
            if (f.Kind is "checkbox" or "radio")
            {
                var ticked = f.Checked;
                foreach (var kv in checks)
                {
                    if (kv.Value is bool b && Hit(f.Name, kv.Key)) { ticked = b; used.Add(kv.Key); }
                    else if (kv.Value is string labelsWanted && Regex.IsMatch(f.Name, "\\$" + Regex.Escape(kv.Key) + "\\$\\d+$"))
                    {
                        var label = f.Id != null && labels.TryGetValue(f.Id, out var l) ? l : "";
                        ticked = labelsWanted.Split('|').Any(w => label.Equals(w, StringComparison.OrdinalIgnoreCase));
                        used.Add(kv.Key);
                    }
                }
                if (ticked) data.Add(new(f.Name, string.IsNullOrEmpty(f.Value) ? "on" : f.Value));
                continue;
            }
            var value = f.Value ?? "";
            foreach (var kv in values)
            {
                if (!Hit(f.Name, kv.Key)) continue;
                used.Add(kv.Key);
                if (f.Kind == "select" && kv.Value.StartsWith("text:"))
                {
                    var opt = f.Options.FirstOrDefault(o => o.Text.Contains(kv.Value.Substring(5), StringComparison.OrdinalIgnoreCase));
                    value = opt.Value ?? throw new Exception($"option '{kv.Value}' not in {f.Name}: {string.Join(" / ", f.Options.Select(o => o.Text))}");
                }
                else value = kv.Value;
            }
            data.Add(new(f.Name, value));
        }
        var missing = values.Keys.Concat(checks.Keys).Where(k => !used.Contains(k)).ToList();
        if (missing.Count > 0) throw new Exception($"fields not found on {Url}: {string.Join(", ", missing)}");
        data.Add(new(btn.Name, btn.Value));
        if (_file is { } file)
        {
            var input = fields.FirstOrDefault(f => f.Kind == "file" && Match(f.Name, file.Field)) ?? throw new Exception($"file input not found: {file.Field} on {Url}");
            var multipart = new MultipartFormDataContent();
            foreach (var kv in data) multipart.Add(new StringContent(kv.Value), "\"" + kv.Key + "\"");
            var part = new ByteArrayContent(file.Content);
            part.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue(file.FileName.EndsWith(".csv") ? "text/csv" : "application/octet-stream");
            multipart.Add(part, "\"" + input.Name + "\"", "\"" + file.FileName + "\"");
            return Send(Url, multipart, follow);
        }
        return Send(Url, data, follow);
    }

    public string Text() => Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(Regex.Replace(Body, "(?s)<script.*?</script>|<style.*?</style>", " "), "<[^>]+>", " ")), "\\s+", " ");

    public string Errors()
    {
        var m = Regex.Match(Body, "(?s)class=\"alert alert-danger\"[^>]*>(.*?)</div>");
        return m.Success ? Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(m.Groups[1].Value, "<[^>]+>", " | ")), "[\\s|]+\\|[\\s|]*", " | ").Trim(' ', '|') : "";
    }

    public List<string> Links(string pattern) =>
        Regex.Matches(Body, "href=(?:\"([^\"]*)\"|'([^']*)')").Cast<Match>().Select(m => WebUtility.HtmlDecode(m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value)).Where(h => Regex.IsMatch(h, pattern)).Distinct().ToList();

    public static string QueryValue(string url, string key) => Regex.Match(url, "[?&]" + key + "=([^&#]+)").Groups[1].Value;

    public static Browser Login(string email, string password, string name)
    {
        var b = new Browser(name);
        b.Get("/Account/Login");
        b.Post("SignInButton", new() { ["Email"] = email, ["Password"] = password });
        if (b.Url.Contains("/Account/Login")) throw new Exception($"login failed for {email}: {b.Errors()}");
        return b;
    }
}
