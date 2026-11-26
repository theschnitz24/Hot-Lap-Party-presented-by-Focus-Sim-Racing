using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Cryptography;
using System.Windows.Forms;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Web.WebView2.WinForms;
using QRCoder;

namespace HotLapParty;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, "HotLapParty-LocalHost", out var first);
        if (!first) { MessageBox.Show("Hot Lap Party is already running."); return; }
        WebApplication? app = null;
        try
        {
            var engine = new PartyEngine();
            var hostKey = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://0.0.0.0:8765");
            app = builder.Build();
            var resource = Assembly.GetExecutingAssembly().GetManifestResourceNames().Single(x => x.EndsWith(".Ui.html"));
            using var sr = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(resource)!);
            var html = sr.ReadToEnd();
            bool Host(HttpContext c) => c.Connection.RemoteIpAddress is { } ip && IPAddress.IsLoopback(ip)
                && c.Request.Headers["X-Party-Key"].ToString() == hostKey;
            bool Guest(HttpContext c) => engine.Authorize(c.Request.Headers["X-Party-Key"].ToString());
            bool Allowed(HttpContext c) => Host(c) || Guest(c);
            IResult Denied() => Results.StatusCode(403);
            app.Use(async (c,next) => {
                c.Response.Headers["Cache-Control"] = "no-store";
                c.Response.Headers["Referrer-Policy"] = "no-referrer";
                c.Response.Headers["X-Content-Type-Options"] = "nosniff";
                await next();
            });
            app.MapGet("/", () => Results.Content(html, "text/html; charset=utf-8"));
            app.MapGet("/tv", (HttpContext c) => LocalViewer(c) ? Results.Content(html, "text/html; charset=utf-8") : Denied());
            app.MapGet("/api/tv/state", (HttpContext c) => LocalViewer(c) ? Results.Json(engine.Snapshot(false,true)) : Denied());
            app.MapGet("/api/tv/qr", (HttpContext c, string? address) => {
                if (!LocalViewer(c) || engine.Game==null || engine.GuestKey is not { } key) return Denied();
                var local=c.Connection.LocalIpAddress;
                var lan=local!=null && IPAddress.IsLoopback(local)
                    ? (address!=null && Networks().Contains(address) ? address : Networks().FirstOrDefault())
                    : local?.ToString();
                if(lan==null || !Networks().Contains(lan)) return Denied();
                return InviteQr(lan,key);
            });
            app.MapGet("/api/state", (HttpContext c) => Allowed(c) ? Results.Json(engine.Snapshot(Host(c))) : Denied());
            app.MapGet("/api/networks", (HttpContext c) => Host(c) ? Results.Json(Networks()) : Denied());
            app.MapPost("/api/start", (HttpContext c, StartRequest r) => Host(c) ? Safe(() => engine.Start(r.Name,r.Game)) : Denied());
            app.MapPost("/api/join", (HttpContext c, JoinRequest r) => Allowed(c) ? Safe(() => engine.Join(r.Name,r.DriverId)) : Denied());
            app.MapPost("/api/end", (HttpContext c) => Host(c) ? Safe(engine.End) : Denied());
            app.MapPost("/api/remove", (HttpContext c, RemoveRequest r) => Host(c) ? Safe(() => engine.Remove(r.Id)) : Denied());
            app.MapPost("/api/demo", (HttpContext c) => Host(c) ? Safe(engine.DemoLap) : Denied());
            app.MapGet("/api/qr", (HttpContext c, string address) => {
                if (!Host(c) || !Networks().Contains(address) || engine.GuestKey is not { } key) return Denied();
                return InviteQr(address,key);
            });
            app.StartAsync().GetAwaiter().GetResult();
            using var worker = new TelemetryWorker(engine);
            var url = $"http://127.0.0.1:8765/?host={hostKey}";
            using var form = new Form { Text = "Hot Lap Party", Width=1100, Height=800, MinimumSize=new System.Drawing.Size(720,600) };
            var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "HotLapParty", "WebView2");
            Directory.CreateDirectory(profile);
            var view = new WebView2 {
                Dock = DockStyle.Fill,
                CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = profile }
            };
            form.Controls.Add(view);
            form.Shown += async (_,_) => {
                try {
                    await view.EnsureCoreWebView2Async();
                    view.CoreWebView2.NavigationStarting += (_, e) => {
                        if (!Uri.TryCreate(e.Uri,UriKind.Absolute,out var u) || u.Host!="127.0.0.1" || u.Port!=8765) e.Cancel=true;
                    };
                    view.CoreWebView2.NewWindowRequested += (_,e) => {
                        e.Handled=true;
                        if (Uri.TryCreate(e.Uri,UriKind.Absolute,out var u) && u.Host=="127.0.0.1" && u.Port==8765)
                            Process.Start(new ProcessStartInfo(e.Uri){UseShellExecute=true});
                    };
                    view.Source = new Uri(url);
                } catch {
                    Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
                    MessageBox.Show("Desktop web view unavailable. Use the browser window; keep this window open to host the party.");
                }
            };
            Application.Run(form);
        }
        catch(Exception ex) { MessageBox.Show(ex.Message,"Hot Lap Party"); }
        finally { if(app!=null) { app.StopAsync().GetAwaiter().GetResult(); app.DisposeAsync().AsTask().GetAwaiter().GetResult(); } }
    }
    static IResult InviteQr(string address,string key) {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode($"http://{address}:8765/?key={key}", QRCodeGenerator.ECCLevel.M);
        using var qr = new PngByteQRCode(data);
        return Results.File(qr.GetGraphic(8), "image/png");
    }
    // The unauthenticated, read-only TV view is limited to directly attached IPv4 subnets.
    static bool LocalViewer(HttpContext c) {
        var remote=c.Connection.RemoteIpAddress;
        var local=c.Connection.LocalIpAddress;
        if(remote==null || local==null)return false;
        if(IPAddress.IsLoopback(remote))return true;
        if(remote.AddressFamily!=AddressFamily.InterNetwork || local.AddressFamily!=AddressFamily.InterNetwork)return false;
        var rb=remote.GetAddressBytes();
        var lb=local.GetAddressBytes();
        foreach(var adapter in NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up))
        foreach(var a in adapter.GetIPProperties().UnicastAddresses){
            if(!a.Address.Equals(local)||a.IPv4Mask==null)continue;
            var mask=a.IPv4Mask.GetAddressBytes();
            if(Enumerable.Range(0,4).All(i=>(rb[i]&mask[i])==(lb[i]&mask[i])))return true;
        }
        return false;
    }
    static IResult Safe(Action action) {
        try { action(); return Results.Ok(new { ok=true }); }
        catch(DuplicateDriverException ex) { return Results.Conflict(new { error=ex.Message, existingDriver=ex.Driver }); }
        catch(InvalidOperationException ex) { return Results.BadRequest(new { error=ex.Message }); }
    }
    static string[] Networks() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)
        .SelectMany(n=>n.GetIPProperties().UnicastAddresses)
        .Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address))
        .Select(a=>a.Address.ToString()).Distinct().ToArray();
    record StartRequest(string Name,string Game);
    record JoinRequest(string? Name, string? DriverId);
    record RemoveRequest(string Id);
}
