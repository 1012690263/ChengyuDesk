using System;
using System.IO;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
namespace Chengyu {
 internal partial class Desk {
    static Desk(){
        ProfileSuffix = ".Tests";
        Environment.SetEnvironmentVariable("WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS",
            "--disable-backgrounding-occluded-windows --disable-renderer-backgrounding " +
            "--disable-background-timer-throttling --disable-features=CalculateNativeWinOcclusion");
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    static readonly string output=Application.StartupPath;
    void PrepareHiddenTestWindow() {
        Opacity = 0;
        ShowInTaskbar = false;
    }
    async Task<string> Run(string script){
        string result=await view.CoreWebView2.ExecuteScriptAsync(script);
        File.AppendAllText(Path.Combine(output,"results.txt"), script.Substring(0, Math.Min(script.Length,56))+" -> "+result+"\r\n");
        return result;
    }
    async Task Check(string code){
        var res=await Run("(()=>{"+code+"})()");
        if(res!="true") throw new Exception("Check failed: "+code+"\n"+res);
    }
    async Task SaveScreen(string name){
        await Task.Delay(650);
        using(var fs=File.Create(Path.Combine(output,name+".png")))
            await view.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,fs);
    }
    async Task RecordDemo(){
        Bounds = new Rectangle(0,0,1680,1050);
        await Task.Delay(700);
        var dir=Path.Combine(output,"frames");
        if(Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        var core=view.CoreWebView2;
        await core.ExecuteScriptAsync(@"(()=>{
            window.__demoCursor = document.createElement('div');
            Object.assign(window.__demoCursor.style, {
                position:'fixed', left:'0', top:'0', width:'22px', height:'22px',
                borderRadius:'50%', pointerEvents:'none', zIndex:'9999',
                background:'radial-gradient(circle, rgba(255,255,255,.95) 0%, rgba(120,232,255,.72) 45%, transparent 72%)',
                boxShadow:'0 0 0 1.5px rgba(255,255,255,.85), 0 0 18px rgba(100,224,255,.85)',
                transform:'translate(-999px,-999px)', opacity:'0', transition:'opacity .18s'
            });
            document.body.appendChild(window.__demoCursor);
            const moveTo=(x,y,active=true)=>{
                window.prismEngine.setPointer(x,y,active);
                window.__demoCursor.style.opacity = active ? '1' : '0';
                window.__demoCursor.style.transform = `translate(${x-11}px,${y-11}px)`;
                const scenes = $$('.gallery-scene');
                scenes.forEach(sc=>{
                    const r=sc.getBoundingClientRect();
                    if(active && x>=r.left && x<=r.right && y>=r.top && y<=r.bottom) sc.dispatchEvent(new MouseEvent('mouseenter'));
                });
            };
            const lerp=(a,b,t)=>a+(b-a)*t;
            const ease=t=>t<.5?2*t*t:1-Math.pow(-2*t+2,2)/2;
            window.__demoStep = (ms) => {
                const W = innerWidth, H = innerHeight;
                const box = q => { const el=$(q); return el ? window.prismEngine.inspect(el)?.base : null; };
                if (ms < 1000) {
                    moveTo(W*0.5, H*0.5, false);
                } else if (ms < 4200) {
                    // Left wing sweep: daybook edge->center->edge -> clock -> vinyl player -> exit rebound
                    const d = box('.daybook'), clk = box('.clock'), pl = box('.player');
                    if (d && clk && pl) {
                        const pts = [
                            [1000, d.left+12, d.cy],
                            [1650, d.left+d.width-10, d.cy],
                            [2200, clk.left+10, clk.cy],
                            [2750, clk.left+clk.width-10, clk.cy+12],
                            [3350, pl.left+20, pl.cy],
                            [3800, pl.left+pl.width-16, pl.cy],
                            [4200, W*0.48, H*0.52]
                        ];
                        for (let i=0;i<pts.length-1;i++){
                            if(ms>=pts[i][0] && ms<=pts[i+1][0]){
                                const t=ease((ms-pts[i][0])/(pts[i+1][0]-pts[i][0]));
                                moveTo(lerp(pts[i][1],pts[i+1][1],t), lerp(pts[i][2],pts[i+1][2],t), ms<3920);
                                break;
                            }
                        }
                    }
                } else if (ms < 6800) {
                    // Right wing sweep: top group -> tools -> Wi-Fi/stats -> exit elastic rebound
                    const gs = $$('.group'), conn = box('.connection'), st = box('.stats');
                    const g0 = gs[0] ? window.prismEngine.inspect(gs[0])?.base : null;
                    if (g0 && conn && st) {
                        const pts = [
                            [4200, W*0.56, g0.cy],
                            [4550, g0.left+12, g0.cy],
                            [5150, g0.left+g0.width-12, g0.cy+16],
                            [5700, conn.left+16, conn.cy],
                            [6200, st.left+st.width-14, st.cy],
                            [6800, W*0.52, H*0.5]
                        ];
                        for (let i=0;i<pts.length-1;i++){
                            if(ms>=pts[i][0] && ms<=pts[i+1][0]){
                                const t=ease((ms-pts[i][0])/(pts[i+1][0]-pts[i][0]));
                                moveTo(lerp(pts[i][1],pts[i+1][1],t), lerp(pts[i][2],pts[i+1][2],t), ms<6400);
                                break;
                            }
                        }
                    }
                } else if (ms < 10600) {
                    // 3D Dynamic Matrix: sweep across cells showing whole-grid tilt + cell Z-lift + label reveal
                    if (current !== 3) { go(3); moveTo(W*0.5, H*0.5, false); }
                    const cells = $$('.prism-matrix-cell').map(c=>window.prismEngine.inspect(c)?.base);
                    if (cells.length >= 9 && cells[0]) {
                        const pts = [
                            [6800, W*0.5, H*0.5],
                            [7150, cells[6].cx, cells[6].cy],
                            [7850, cells[6].cx, cells[6].cy],
                            [8450, cells[4].cx, cells[4].cy],
                            [9150, cells[5].cx, cells[5].cy],
                            [9850, cells[0].cx, cells[0].cy],
                            [10600, W*0.5, H*0.5]
                        ];
                        for (let i=0;i<pts.length-1;i++){
                            if(ms>=pts[i][0] && ms<=pts[i+1][0]){
                                const t=ease((ms-pts[i][0])/(pts[i+1][0]-pts[i][0]));
                                moveTo(lerp(pts[i][1],pts[i+1][1],t), lerp(pts[i][2],pts[i+1][2],t), ms>=7100 && ms<10150);
                                break;
                            }
                        }
                    }
                } else if (ms < 13100) {
                    // Curved 3D Game Cover Wall
                    if (current !== 1) { go(1); moveTo(W*0.5, H*0.5, false); }
                    const cards = $$('.gameCard').map(c=>window.prismEngine.inspect(c)?.base);
                    const scenes = $$('.gallery-scene').map(s=>s.getBoundingClientRect());
                    if (cards.length >= 2 && cards[0]) {
                        const s0 = scenes[0] || {left:cards[0].left,top:cards[0].top+cards[0].height+30,width:160,height:80};
                        const s1 = scenes[1] || {left:cards[1].left,top:cards[1].top+cards[1].height+30,width:160,height:80};
                        const pts = [
                            [10600, cards[0].left+25, cards[0].cy],
                            [11300, cards[0].left+cards[0].width-25, cards[0].cy-20],
                            [11950, cards[1].cx, cards[1].cy],
                            [12500, s1.left+s1.width/2, s1.top+s1.height/2],
                            [13100, s0.left+s0.width/2, s0.top+s0.height/2]
                        ];
                        for (let i=0;i<pts.length-1;i++){
                            if(ms>=pts[i][0] && ms<=pts[i+1][0]){
                                const t=ease((ms-pts[i][0])/(pts[i+1][0]-pts[i][0]));
                                moveTo(lerp(pts[i][1],pts[i+1][1],t), lerp(pts[i][2],pts[i+1][2],t), true);
                                break;
                            }
                        }
                    }
                } else if (ms < 15100) {
                    // Dark Obsidian Prism Mode with sweep
                    if (current !== 0) { go(0); }
                    if (state.prefs.theme !== 'dark') { state.prefs.theme = 'dark'; appearance(); }
                    const g0 = $$('.group')[0] ? window.prismEngine.inspect($$('.group')[0])?.base : null;
                    const clk = box('.clock');
                    if (g0 && clk) {
                        const t = ease(Math.min(1, (ms - 13100) / 1500));
                        moveTo(lerp(clk.left+10, g0.left+g0.width-15, t), lerp(clk.cy, g0.cy+60, t), ms < 14750);
                    }
                } else {
                    // 3D Zen Wing Scatter -> Restore
                    moveTo(W*0.5, H*0.5, false);
                    if (ms >= 15100 && ms < 16050 && !document.body.classList.contains('zen')) zen(true);
                    if (ms >= 16050 && document.body.classList.contains('zen')) { state.prefs.theme='light'; appearance(); zen(false); }
                }
                window.prismEngine.step(1/30);
            };
        })()");
        using(var index=File.CreateText(Path.Combine(dir,"timings.txt"))){
            int totalFrames = 510; // 17.0 seconds at 30fps
            for(int f=0; f<totalFrames; f++){
                int ms = (int)Math.Round(f * 1000.0 / 30.0);
                await core.ExecuteScriptAsync("window.__demoStep(" + ms + ");");
                await Task.Delay(12);
                using(var file=File.Create(Path.Combine(dir, ms+".jpg")))
                    await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, file);
                index.WriteLine(ms);
            }
        }
        await core.ExecuteScriptAsync("localStorage.clear()");
    }
    static void MakePoster(string file, int w, int h, string title, string sub, Color c1, Color c2, Color accent, int style) {
        using (var bmp = new Bitmap(w, h))
        using (var g = Graphics.FromImage(bmp)) {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var bg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, w, h), c1, c2, 52f))
                g.FillRectangle(bg, 0, 0, w, h);
            using (var glow = new SolidBrush(Color.FromArgb(62, accent)))
                g.FillEllipse(glow, (int)(w * 0.42), (int)(h * 0.10), (int)(w * 0.72), (int)(w * 0.72));
            using (var orb = new SolidBrush(Color.FromArgb(145, accent)))
                g.FillEllipse(orb, (int)(w * 0.54), (int)(h * 0.18), (int)(w * 0.34), (int)(w * 0.34));
            using (var sheen = new SolidBrush(Color.FromArgb(26, 255, 255, 255))) {
                var pts = style % 2 == 0
                    ? new Point[] { new Point(0, (int)(h * 0.62)), new Point((int)(w * 0.42), (int)(h * 0.44)), new Point(w, (int)(h * 0.56)), new Point(w, h), new Point(0, h) }
                    : new Point[] { new Point(0, (int)(h * 0.54)), new Point((int)(w * 0.62), (int)(h * 0.38)), new Point(w, (int)(h * 0.60)), new Point(w, h), new Point(0, h) };
                g.FillPolygon(sheen, pts);
            }
            using (var rim = new Pen(Color.FromArgb(90, 255, 255, 255), 2f)) {
                g.DrawEllipse(rim, (int)(w * 0.14), (int)(h * 0.24), (int)(w * 0.48), (int)(w * 0.48));
            }
            using (var fade = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, (int)(h * 0.55), w, (int)(h * 0.46)), Color.FromArgb(0, 10, 14, 24), Color.FromArgb(215, 10, 14, 24), 90f))
                g.FillRectangle(fade, 0, (int)(h * 0.55), w, (int)(h * 0.46));
            float titleSize = w > h ? 34f : 38f;
            float subSize = w > h ? 15f : 17f;
            using (var fTitle = new Font("Segoe UI", titleSize, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fSub = new Font("Segoe UI", subSize, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var bWhite = new SolidBrush(Color.White))
            using (var bSub = new SolidBrush(Color.FromArgb(215, 232, 240, 255))) {
                float padX = w * 0.08f;
                if (w > h) {
                    // Wide hero banner: place subtle badge top-left so bottom-left UI caption never collides
                    g.DrawString(sub, fSub, bSub, padX, h * 0.14f);
                } else {
                    float padY = h * 0.78f;
                    g.DrawString(title, fTitle, bWhite, padX, padY);
                    g.DrawString(sub, fSub, bSub, padX + 2, padY + titleSize + 10);
                }
            }
            bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        }
    }
    async Task RecordShowcase(){
        Bounds = new Rectangle(0, 0, 1920, 1200);
        await Task.Delay(700);
        var scDir = Path.Combine(output, "showcase");
        var artDir = Path.Combine(scDir, "art");
        var gifDir = Path.Combine(scDir, "gif_frames");
        if (Directory.Exists(scDir)) Directory.Delete(scDir, true);
        Directory.CreateDirectory(artDir);
        Directory.CreateDirectory(gifDir);

        string p1 = Path.Combine(artDir, "g1_poster.png"), h1 = Path.Combine(artDir, "g1_hero.png");
        string p2 = Path.Combine(artDir, "g2_poster.png"), h2 = Path.Combine(artDir, "g2_hero.png");
        string p3 = Path.Combine(artDir, "g3_poster.png"), h3 = Path.Combine(artDir, "g3_hero.png");
        string p4 = Path.Combine(artDir, "g4_poster.png"), h4 = Path.Combine(artDir, "g4_hero.png");
        MakePoster(p1, 600, 900, "Sakura Drift", "OPEN WORLD · RACING", Color.FromArgb(242, 134, 174), Color.FromArgb(88, 42, 118), Color.FromArgb(255, 214, 224), 0);
        MakePoster(h1, 1200, 440, "Sakura Drift", "CHENGYU SHOWCASE EDITION", Color.FromArgb(242, 134, 174), Color.FromArgb(88, 42, 118), Color.FromArgb(255, 214, 224), 0);
        MakePoster(p2, 600, 900, "Prism Horizon", "CYBER · ACTION RPG", Color.FromArgb(44, 152, 245), Color.FromArgb(24, 34, 96), Color.FromArgb(118, 240, 255), 1);
        MakePoster(h2, 1200, 440, "Prism Horizon", "NEON CURVED REALM", Color.FromArgb(44, 152, 245), Color.FromArgb(24, 34, 96), Color.FromArgb(118, 240, 255), 1);
        MakePoster(p3, 600, 900, "Coastal Odyssey", "ADVENTURE · INDIE", Color.FromArgb(32, 184, 178), Color.FromArgb(28, 72, 124), Color.FromArgb(255, 216, 138), 2);
        MakePoster(h3, 1200, 440, "Coastal Odyssey", "SUNLIT ARCHIPELAGO", Color.FromArgb(32, 184, 178), Color.FromArgb(28, 72, 124), Color.FromArgb(255, 216, 138), 2);
        MakePoster(p4, 600, 900, "Starlight Atelier", "SIMULATION · FANTASY", Color.FromArgb(128, 86, 232), Color.FromArgb(28, 24, 72), Color.FromArgb(255, 206, 146), 3);
        MakePoster(h4, 1200, 440, "Starlight Atelier", "CELESTIAL CRAFT", Color.FromArgb(128, 86, 232), Color.FromArgb(28, 24, 72), Color.FromArgb(255, 206, 146), 3);

        var gamesJson = json.Serialize(new object[] {
            new { id = "demo-g1", name = "Sakura Drift", path = "steam://rungameid/10001", kind = "game", cover = p1, hero = h1 },
            new { id = "demo-g2", name = "Prism Horizon", path = "steam://rungameid/10002", kind = "game", cover = p2, hero = h2 },
            new { id = "demo-g3", name = "Coastal Odyssey", path = "steam://rungameid/10003", kind = "game", cover = p3, hero = h3 },
            new { id = "demo-g4", name = "Starlight Atelier", path = "steam://rungameid/10004", kind = "game", cover = p4, hero = h4 }
        });

        var core = view.CoreWebView2;
        await core.ExecuteScriptAsync(@"((demoGames)=>{
            // Register vibrant enamel icons for 100% synthetic demo apps (zero real machine paths!)
            enamel('vscode','#5cc8ff','#1e88e5','#0d47a1','<rect x=""4"" y=""4"" width=""40"" height=""40"" rx=""11"" fill=""COLOR""/><path d=""M31 12 17 24l14 12 5-2.6V14.6z"" fill=""#ffffff"" fill-opacity="".95""/><path d=""M12 18.5 17 24l-5 5.5 3 2.5 9-8-9-8z"" fill=""#b3e5fc""/>');
            enamel('browser','#70e6ff','#3b82f6','#1e3a8a','<circle cx=""24"" cy=""24"" r=""20"" fill=""COLOR""/><circle cx=""24"" cy=""24"" r=""11"" fill=""#ffffff"" fill-opacity="".92""/><circle cx=""24"" cy=""24"" r=""6.2"" fill=""DEEP""/><path d=""M24 4a20 20 0 0 1 17.5 10.2H24z"" fill=""#5eead4"" fill-opacity="".8""/>');
            enamel('terminal','#526075','#1f2937','#0f172a','<rect x=""4"" y=""7"" width=""40"" height=""34"" rx=""8"" fill=""COLOR""/><rect x=""6"" y=""9"" width=""36"" height=""30"" rx=""6"" fill=""DEEP""/><path d=""m13 18 7 6-7 6m10 0h11"" stroke=""#6ee7b7"" stroke-width=""3.2"" stroke-linecap=""round"" stroke-linejoin=""round""/>');
            enamel('music_app','#ff9db8','#f43f5e','#9f1239','<rect x=""4"" y=""4"" width=""40"" height=""40"" rx=""12"" fill=""COLOR""/><path d=""M20 32V16l13-3v16"" stroke=""#fff"" stroke-width=""3.2"" stroke-linecap=""round"" stroke-linejoin=""round""/><circle cx=""16.5"" cy=""32"" r=""4.2"" fill=""#fff""/><circle cx=""29.5"" cy=""29"" r=""4.2"" fill=""#fff""/>');
            enamel('design','#c084fc','#7c3aed','#4c1d95','<rect x=""4"" y=""4"" width=""40"" height=""40"" rx=""12"" fill=""COLOR""/><circle cx=""19"" cy=""18"" r=""5.2"" fill=""#fde047""/><circle cx=""29"" cy=""18"" r=""5.2"" fill=""#f472b6""/><circle cx=""19"" cy=""29"" r=""5.2"" fill=""#38bdf8""/><circle cx=""29"" cy=""29"" r=""5.2"" fill=""#4ade80""/>');
            enamel('git_app','#fdba74','#f97316','#c2410c','<rect x=""4"" y=""4"" width=""40"" height=""40"" rx=""12"" fill=""COLOR""/><circle cx=""17"" cy=""15"" r=""3.4"" fill=""#fff""/><circle cx=""31"" cy=""19"" r=""3.4"" fill=""#fff""/><circle cx=""17"" cy=""33"" r=""3.4"" fill=""#fff""/><path d=""M17 18.5v11M17 24c8 0 14-1 14-5"" stroke=""#fff"" stroke-width=""2.8"" stroke-linecap=""round""/>');
            enamel('video_app','#818cf8','#4f46e5','#312e81','<rect x=""4"" y=""7"" width=""40"" height=""34"" rx=""10"" fill=""COLOR""/><path d=""m20 17 12 7-12 7z"" fill=""#fff""/>');
            enamel('game_pad','#67e8f9','#06b6d4','#155e75','<rect x=""4"" y=""4"" width=""40"" height=""40"" rx=""12"" fill=""COLOR""/><rect x=""10"" y=""16"" width=""28"" height=""16"" rx=""8"" fill=""#fff"" fill-opacity="".95""/><path d=""M17 21v6m-3-3h6"" stroke=""DEEP"" stroke-width=""2.5"" stroke-linecap=""round""/><circle cx=""30"" cy=""22.5"" r=""1.6"" fill=""#f43f5e""/><circle cx=""33"" cy=""25.5"" r=""1.6"" fill=""#3b82f6""/>');

            const mockDesktop = [
                { name:'VS Code', path:'@demo-vscode', kind:'app', glyph:'vscode', tone:0 },
                { name:'浏览器', path:'@demo-browser', kind:'app', glyph:'browser', tone:0 },
                { name:'终端', path:'@demo-term', kind:'app', glyph:'terminal', tone:5 },
                { name:'设计画板', path:'@demo-design', kind:'app', glyph:'design', tone:3 },
                { name:'音乐', path:'@demo-music', kind:'app', glyph:'music_app', tone:4 },
                { name:'Git 工具', path:'@demo-git', kind:'app', glyph:'git_app', tone:2 },
                { name:'视频剪辑', path:'@demo-video', kind:'app', glyph:'video_app', tone:3 },
                { name:'游戏中心', path:'@demo-game', kind:'app', glyph:'game_pad', tone:1 }
            ];
            const mockDevice = { online:true, wireless:true, adapter:'Chengyu_5G', ssid:'Chengyu_5G', speed:866, charging:true, volume:42, muted:false, brightness:82, btConnected:1, btPrimary:'Studio Buds Pro' };
            const mockWindows = [
                { hwnd:'1001', title:'ChengyuDesk — Visual Studio Code', proc:'Code', path:'', active:true, minimized:false },
                { hwnd:'1002', title:'设计灵感与文档 - 文件资源管理器', proc:'explorer', path:'', active:false, minimized:false },
                { hwnd:'1003', title:'Sakura Lo-Fi Chill Radio', proc:'msedge', path:'', active:false, minimized:true }
            ];
            const mockSmtc = {
                active:true, playing:true, title:'Sakura Breeze (Lo-Fi)', artist:'Chengyu Studio',
                appName:'网易云音乐', duration:215, position:84, art:'', selected:'auto',
                sessions:[
                    { id:'demo1', appName:'网易云音乐', title:'Sakura Breeze (Lo-Fi)', playing:true },
                    { id:'demo2', appName:'Edge 浏览器', title:'Lo-Fi Chill Radio', playing:false }
                ]
            };

            // Intercept ALL host bridge calls so ZERO real personal machine data can ever appear!
            const origCall = window.call;
            window.call = (action, arg, files) => {
                if (action === 'connections') return Promise.resolve(mockDevice);
                if (action === 'wifiDetails') return Promise.resolve({
                    enabled:true, canToggle:true,
                    networks:[
                        { ssid:'Chengyu_5G', signal:96, connected:true, hasProfile:true, profile:'Chengyu_5G' },
                        { ssid:'Studio_Guest', signal:74, connected:false, hasProfile:true, profile:'Studio_Guest' },
                        { ssid:'Prism_Lab_6E', signal:58, connected:false, hasProfile:false, profile:'' }
                    ]
                });
                if (action === 'btDetails') return Promise.resolve({
                    enabled:true, canToggle:true,
                    devices:[
                        { name:'Studio Buds Pro', connected:true },
                        { name:'Mechanical Keyboard', connected:true }
                    ]
                });
                if (action === 'brightness') return Promise.resolve(82);
                if (action === 'windows') return Promise.resolve(mockWindows);
                if (action === 'smtc' || action === 'smtcSelect') return Promise.resolve(mockSmtc);
                if (action === 'bin') return Promise.resolve({ count:3, bytes:128400 });
                if (action === 'stats') return Promise.resolve({ cpu:8, memory:34, disk:12, battery:92 });
                if (action === 'desktop' || action === 'folder' || action === 'apps') return Promise.resolve(mockDesktop);
                if (action === 'games') return Promise.resolve(demoGames);
                if (action === 'icon') return Promise.resolve('');
                return origCall(action, arg, files);
            };

            ctx.wallpaper = '';
            ctx.desktop = mockDesktop.slice();
            ctx.folders = { desktop:'@demo-desk', download:'@demo-dl', docs:'@demo-docs', pictures:'@demo-pics', music:'@demo-mus' };
            mappingCache.set('@desktop', mockDesktop.slice());
            steam = demoGames.slice();
            startApps = mockDesktop.slice();
            deviceInfo = mockDevice;
            winCache = mockWindows.slice();
            winSig = '';
            binInfo = { count:3, bytes:128400 };

            // Clean state
            localStorage.clear();
            state = initialState();
            state.prefs.theme = 'light';
            state.prefs.wall = 'sakura';
            state.prefs.matrixCols = 4;
            state.prefs.matrixRows = 3;
            state.prefs.backdropText = '';
            state.prefs.backdropSub = 'CHENGYU PRISM · 4.0';
            state.stickers = [0, 2];
            state.stickerCustom = {};
            state.widgets = [];
            const tools = toolItems();
            const findT = g => tools.find(x => x.glyph === g) || tools[0];
            state.shelf = {
                keys: [
                    { name:'桌面', path:'@demo-desk', kind:'folder', glyph:'folder', tone:2, key:'Q' },
                    { name:'下载', path:'@demo-dl', kind:'folder', glyph:'download', tone:1, key:'W' },
                    { name:'文档', path:'@demo-docs', kind:'folder', glyph:'file', tone:2, key:'E' },
                    { name:'图片', path:'@demo-pics', kind:'folder', glyph:'image', tone:3, key:'R' },
                    { name:'音乐', path:'@demo-mus', kind:'folder', glyph:'music_app', tone:4, key:'T' }
                ],
                rail: [findT('screen'), mockDesktop[1], mockDesktop[0], mockDesktop[2], findT('settings')],
                stars: [mockDesktop[1], mockDesktop[0], mockDesktop[4], mockDesktop[3]],
                side: [findT('note'), findT('calc'), findT('snip')]
            };
            const todayKey = new Date().toISOString().slice(0,10);
            state.todos = { [todayKey]: [{ text:'调整 3D 曲面棱镜弧度', done:true }, { text:'完成 GitHub 开源文档与动图', done:false }] };
            samples[0] = [14,12,15,11,9,13,10,8,11,9,7,8];
            samples[1] = [31,32,33,34,33,35,34,33,34,35,34,34];
            samples[2] = [18,14,16,12,15,11,13,10,12,11,13,12];

            appearance();
            wallpaper();
            go(0);
            window.updateSmtc?.(audio, mockSmtc);
            showDevices();
            paintMeters({ cpu:8, memory:34, disk:12, battery:92 });
            paintWindows(true);
            paintRailTasks(true);
            $('#toast').classList.remove('show');
        })(" + gamesJson + ");");
        await Task.Delay(750);

        // 1. Light Sakura Prism Mode (subtle magnetic gleam on top-right group)
        await core.ExecuteScriptAsync(@"(()=>{
            $('#toast').classList.remove('show');
            const g0 = $$('.group')[0], b = g0 && window.prismEngine.inspect(g0)?.base;
            if (b) { window.prismEngine.setPointer(b.left + b.width * 0.28, b.cy, true); window.prismEngine.step(0.5); }
        })()");
        await Task.Delay(350);
        using (var fs = File.Create(Path.Combine(scDir, "preview-light.png")))
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);

        // 2. Dark Obsidian Prism Mode
        await core.ExecuteScriptAsync(@"(()=>{
            state.prefs.theme = 'dark'; appearance(); $('#toast').classList.remove('show');
            const pl = $('.player'), b = pl && window.prismEngine.inspect(pl)?.base;
            if (b) { window.prismEngine.setPointer(b.left + b.width * 0.72, b.cy, true); window.prismEngine.step(0.5); }
        })()");
        await Task.Delay(450);
        using (var fs = File.Create(Path.Combine(scDir, "preview-dark.png")))
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);

        // 3. 3D Dynamic Glass Matrix (4x3 with hovered cell pop-out)
        await core.ExecuteScriptAsync(@"(()=>{
            state.prefs.theme = 'light'; appearance(); go(3); $('#toast').classList.remove('show');
        })()");
        await Task.Delay(450);
        await core.ExecuteScriptAsync(@"(()=>{
            const c = $$('.prism-matrix-cell')[5], b = c && window.prismEngine.inspect(c)?.base;
            if (b) { window.prismEngine.setPointer(b.cx, b.cy, true); window.prismEngine.step(0.5); }
        })()");
        await Task.Delay(300);
        using (var fs = File.Create(Path.Combine(scDir, "preview-matrix.png")))
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);

        // 4. Curved 3D Game Library (4 original procedural demo posters + hero banner strip)
        await core.ExecuteScriptAsync(@"(()=>{
            window.prismEngine.setPointer(0, 0, false); window.prismEngine.step(0.4);
            go(1); $('#toast').classList.remove('show');
        })()");
        await Task.Delay(700);
        await core.ExecuteScriptAsync(@"(()=>{
            const sc = $$('.gallery-scene')[1]; if (sc) sc.dispatchEvent(new MouseEvent('mouseenter'));
            const c1 = $$('.gameCard')[1], b = c1 && window.prismEngine.inspect(c1)?.base;
            if (b) { window.prismEngine.setPointer(b.left + b.width * 0.35, b.cy - 20, true); window.prismEngine.step(0.5); }
        })()");
        await Task.Delay(350);
        using (var fs = File.Create(Path.Combine(scDir, "preview-games.png")))
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);

        // 5. Infinite Canvas 4.0 (Sticky Notes + Bezier Arrow Links + Vector Sketchpad)
        await core.ExecuteScriptAsync(@"(()=>{
            window.prismEngine.setPointer(0, 0, false);
            const c0 = { id:uid(), type:'note', x:-515, y:-205, w:265, h:170, tone:0, text:'✨ 澄屿棱镜 4.0 设计要点\n\n• 环抱式 3D 曲面屏透视\n• 60fps 弹簧阻尼零重绘管线\n• Wallpaper Engine 真透明透传' };
            const c1 = { id:uid(), type:'note', x:-515, y:10, w:265, h:165, tone:1, text:'🚀 无限画布工作流\n\n• Ctrl+V 粘贴剪贴板截图\n• 贝塞尔曲线箭头连线\n• 矢量白纸画板 + 2x PNG 导出' };
            state.pages[2].data = { x:0, y:0, z:1, cards:[c0, c1], edges:[] };
            go(2); $('#toast').classList.remove('show');
            const sk = canvas.addSketch({ x:-180, y:-205 });
            const ctrl = canvas.getSketchCtrl(sk);
            ctrl.addDemoStroke({ tool:'highlighter', color:'#fde047', size:11, pts:[[34,90,1],[130,84,1],[218,92,1]] });
            ctrl.addDemoStroke({ tool:'pen', color:'#1e293b', size:4.2, pts:[[42,148,0.9],[80,104,1.15],[120,152,0.95],[162,106,1.15],[204,148,0.9]] });
            ctrl.addDemoStroke({ tool:'rect', color:'#2563eb', size:3.2, x1:248, y1:58, x2:446, y2:146 });
            ctrl.addDemoStroke({ tool:'text', x:268, y:88, color:'#1e3a8a', fontSize:20, text:'澄屿灵感画板 4.0' });
            ctrl.addDemoStroke({ tool:'arrow', color:'#e11d48', size:3.5, x1:208, y1:130, x2:242, y2:114 });
            ctrl.addDemoStroke({ tool:'ellipse', color:'#7c3aed', size:3.2, x1:264, y1:192, x2:434, y2:274 });
            ctrl.addDemoStroke({ tool:'text', x:286, y:222, color:'#5b21b6', fontSize:17, text:'3D Prism Engine' });
            ctrl.addDemoStroke({ tool:'arrow', color:'#0ea5e9', size:3.2, x1:348, y1:150, x2:348, y2:186 });
            canvas.addEdge(c0, sk);
            canvas.addEdge(c1, sk);
            $('#toast').classList.remove('show');
        })()");
        await Task.Delay(500);
        using (var fs = File.Create(Path.Combine(scDir, "preview-canvas.png")))
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);

        // 6. Custom Free Widgets + In-Place Wi-Fi Glass Control Popover
        await core.ExecuteScriptAsync(@"(()=>{
            go(0); $('#toast').classList.remove('show');
            state.widgets = [
                { id:uid(), type:'sticker', shape:'polaroid', image:'', sprite:3, size:146, rot:-4, caption:'Spring Prism', x:0.32, y:0.12 },
                { id:uid(), type:'bubble', shape:'circle', size:72, item:ctx.desktop[0], x:0.33, y:0.62 },
                { id:uid(), type:'bubble', shape:'pill', size:72, item:ctx.desktop[2], x:0.42, y:0.62 }
            ];
            renderFreeWidgets();
            const wb = $('[data-pop=""wifi""]');
            if (wb) wb.click();
            $('#toast').classList.remove('show');
        })()");
        await Task.Delay(550);
        using (var fs = File.Create(Path.Combine(scDir, "preview-widgets.png")))
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);

        // 7. Capture 120 smooth animated frames (15fps, 8.0s loop) for docs/demo.gif!
        await core.ExecuteScriptAsync(@"(()=>{
            menus.replaceChildren();
            state.widgets = [];
            renderFreeWidgets();
            state.prefs.theme = 'light';
            appearance();
            go(0);
            $('#toast').classList.remove('show');

            window.__scCursor = document.createElement('div');
            Object.assign(window.__scCursor.style, {
                position:'fixed', left:'0', top:'0', width:'22px', height:'22px',
                borderRadius:'50%', pointerEvents:'none', zIndex:'9999',
                background:'radial-gradient(circle, rgba(255,255,255,.95) 0%, rgba(120,232,255,.78) 45%, transparent 72%)',
                boxShadow:'0 0 0 1.5px rgba(255,255,255,.9), 0 0 20px rgba(96,218,255,.9)',
                transform:'translate(-999px,-999px)', opacity:'0'
            });
            document.body.appendChild(window.__scCursor);
            const moveTo = (x, y, active=true) => {
                window.prismEngine.setPointer(x, y, active);
                window.__scCursor.style.opacity = active ? '1' : '0';
                window.__scCursor.style.transform = `translate(${x-11}px,${y-11}px)`;
            };
            const lerp = (a, b, t) => a + (b - a) * t;
            const ease = t => t < .5 ? 2*t*t : 1 - Math.pow(-2*t+2, 2)/2;
            const seg = (ms, pts, activeEnd) => {
                for (let i=0; i<pts.length-1; i++) {
                    if (ms >= pts[i][0] && ms <= pts[i+1][0]) {
                        const t = ease((ms - pts[i][0]) / (pts[i+1][0] - pts[i][0]));
                        moveTo(lerp(pts[i][1], pts[i+1][1], t), lerp(pts[i][2], pts[i+1][2], t), ms < activeEnd);
                        return;
                    }
                }
            };
            window.__scStep = (ms) => {
                const W = innerWidth, H = innerHeight;
                const box = q => { const el=$(q); return el ? window.prismEngine.inspect(el)?.base : null; };
                $('#toast').classList.remove('show');
                if (ms < 3000) {
                    if (current !== 0) go(0);
                    if (state.prefs.theme !== 'light') { state.prefs.theme = 'light'; appearance(); }
                    const d = box('.daybook'), pl = box('.player'), g0 = $$('.group')[0] ? window.prismEngine.inspect($$('.group')[0])?.base : null, conn = box('.connection');
                    if (d && pl && g0 && conn) {
                        seg(ms, [
                            [0, d.left+14, d.cy],
                            [650, d.left+d.width-12, d.cy+10],
                            [1300, pl.left+pl.width-14, pl.cy],
                            [1950, g0.left+14, g0.cy],
                            [2500, conn.left+conn.width-14, conn.cy],
                            [3000, W*0.5, H*0.5]
                        ], 2720);
                    }
                } else if (ms < 5400) {
                    if (current !== 3) { go(3); moveTo(W*0.5, H*0.5, false); }
                    const cells = $$('.prism-matrix-cell').map(c => window.prismEngine.inspect(c)?.base);
                    if (cells.length >= 12 && cells[0]) {
                        seg(ms, [
                            [3000, W*0.5, H*0.5],
                            [3350, cells[0].cx, cells[0].cy],
                            [3950, cells[5].cx, cells[5].cy],
                            [4550, cells[6].cx, cells[6].cy],
                            [5050, cells[10].cx, cells[10].cy],
                            [5400, W*0.5, H*0.5]
                        ], 5200);
                    }
                } else if (ms < 6800) {
                    if (current !== 0) go(0);
                    if (state.prefs.theme !== 'dark') { state.prefs.theme = 'dark'; appearance(); }
                    const g0 = $$('.group')[0] ? window.prismEngine.inspect($$('.group')[0])?.base : null;
                    const clk = box('.clock');
                    if (g0 && clk) {
                        const t = ease(Math.min(1, (ms - 5400) / 1200));
                        moveTo(lerp(clk.left+10, g0.left+g0.width-16, t), lerp(clk.cy, g0.cy+65, t), ms < 6650);
                    }
                } else {
                    moveTo(W*0.5, H*0.5, false);
                    if (ms >= 6800 && ms < 7450 && !document.body.classList.contains('zen')) zen(true);
                    if (ms >= 7450 && document.body.classList.contains('zen')) { state.prefs.theme = 'light'; appearance(); zen(false); }
                }
                window.prismEngine.step(1/15);
            };
        })()");
        await Task.Delay(300);
        int totalFrames = 120; // 8.0s @ 15fps
        for (int f = 0; f < totalFrames; f++) {
            int ms = (int)Math.Round(f * 1000.0 / 15.0);
            await core.ExecuteScriptAsync("window.__scStep(" + ms + ");");
            await Task.Delay(18);
            using (var file = File.Create(Path.Combine(gifDir, string.Format("f_{0:D3}.jpg", f))))
                await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, file);
        }
        await core.ExecuteScriptAsync("localStorage.clear()");
        File.WriteAllText(Path.Combine(scDir, "done.txt"), "OK");
    }
    bool secondRun;
    async partial void OnReady(){
        try {
            PrepareHiddenTestWindow();
            await Task.Delay(1400);
            await Run(@"[document.documentElement.dataset.ready,innerWidth,innerHeight,devicePixelRatio,document.querySelector('#toast').textContent]");
            await Check("return document.documentElement.dataset.ready==='1'");
            if(secondRun){
                await Check("return state.note==='跨启动验证' && state.prefs.notes && $('.notes textarea').value===state.note && state.pages[2].data.cards[0].text==='测试便签'");
                await Run("localStorage.clear()");
                File.WriteAllText(Path.Combine(output,"passed.txt"),"OK");
                Close();
                return;
            }
            await Run(@"localStorage.clear();state=initialState();appearance();go(0);save();");
            for(int i=0;i<14;i++){
                await Task.Delay(410);
                if(await view.CoreWebView2.ExecuteScriptAsync("$$('#desktop img.iconPic').every(i=>i.naturalWidth>0)&&pending.size===0")=="true")break;
            }
            await Task.Delay(800);
            await Run(@"[ctx.desktop.length,steam.length,startApps.length,$$('.tile').length,$$('.tile img').filter(i=>i.naturalWidth).length,$$('.lane').map(l=>[l.clientHeight,l.scrollHeight]),$('.meter').textContent]");
            if(Environment.GetEnvironmentVariable("CHENGYU_SHOWCASE")=="1"){
                await RecordShowcase();Close();return;
            }
            if(Environment.GetEnvironmentVariable("CHENGYU_DEMO")=="1"){
                await RecordDemo();Close();return;
            }
            await SaveScreen("desktop");
            await Check("return !!window.prismEngine && window.prismEngine.cardCount()>=10");
            await Check("const l=window.prismEngine.inspect($('.daybook')),r=window.prismEngine.inspect($('.group'));return l && r && l.ry>8 && r.ry<-8");
            await Check("const el=$('.group'),b=window.prismEngine.inspect(el).base;window.prismEngine.setPointer(b.left+10,b.cy,true);window.prismEngine.step(0.45);const ryL=window.prismEngine.inspect(el).ry;window.prismEngine.setPointer(b.left+b.width-10,b.cy,true);window.prismEngine.step(0.45);const ryR=window.prismEngine.inspect(el).ry;window.prismEngine.setPointer(0,0,false);window.prismEngine.step(0.6);return Math.abs(ryL-ryR)>10");
            await Run("(()=>{const el=$('.group'),b=window.prismEngine.inspect(el).base,t0=performance.now();for(let i=0;i<120;i++){const u=i/119;window.prismEngine.setPointer(b.left+b.width*u,b.cy+(i%2?8:-8),true);window.prismEngine.step(1/60);}window.prismEngine.setPointer(0,0,false);window.prismEngine.step(0.5);return {ms120:+(performance.now()-t0).toFixed(2),msPerFrame:+((performance.now()-t0)/120).toFixed(3)};})()");
            await Task.Delay(500);
            await Run("window.__idleF0=window.prismEngine.frameCount()");
            await Task.Delay(550);
            await Check("return window.prismEngine.frameCount()===window.__idleF0");
            await Check("return !!$('.winlist') && !!$('.backdrop-type .bt-hero')");
            await Check("return $$('#pins .rail-item').length>=5 && (winCache.length===0 || $$('#pins .rail-item.is-running').length>=1) && $('#top').scrollHeight<=$('#top').clientHeight+2");
            await Check("return home().groups[0].path==='@desktop' && itemsFor(home().groups[0]).length===ctx.desktop.length");
            await Run("window.__sys4=null;Promise.all([call('bin'),call('smtc'),call('wifiDetails'),call('btDetails'),call('brightness','')]).then(([b,s,w,bt,br])=>{window.__sys4={b,s,w,bt,br}})");
            await Task.Delay(700);
            await Check("return !!window.__sys4 && typeof window.__sys4.b.count==='number' && typeof window.__sys4.s.active==='boolean' && Array.isArray(window.__sys4.s.sessions) && typeof window.__sys4.w.enabled==='boolean' && Array.isArray(window.__sys4.bt.devices)");
            await Check("return !!$('.tt-src') && $$('.hotkeys button').length===5 && !!$('.ql-edit') && !!$('.tt-needle') && !!$('#volume')");
            await Check("$('.ql-edit').click();const ok=!!$('.ql-list')&&$$('.ql-row').length===5;closeDialog();return ok");
            await Check("$('[data-pop=\"display\"]').click();return !!$('.ctrl-pop') && !!$('#cpBright')");
            await SaveScreen("popover");
            await Check("$('[data-pop=\"wifi\"]').click();return !!$('.ctrl-pop')");
            await Task.Delay(500);
            await Check("return !!$('.trayBtn')");
            await Check("$('.trayBtn').click();return !!$('.tray-pop')");
            await Task.Delay(600);
            await Check("return $$('.tray-pop .tray-cell').length>=0 && !!$('#trayNat') && !!$('#trayRef')");
            await SaveScreen("tray-pop");
            await Check("menus.replaceChildren();return !menus.firstChild");
            await Check("$('.plan').click();$('#todoText').value='test task';$('#newTask').click();return !!$('.agenda .row')&&!!$('.week .busy')");
            await Check("$('.agenda .row input').click();const ok=!$('.week .busy');$('.agenda button').click();closeDialog();return ok");
            await Check("const b=$('.sticker button');const n=b.dataset.sprite;b.click();const ok=n!==b.dataset.sprite;for(let i=0;i<4&&b.dataset.sprite!==n;i++)b.click();return ok&&b.dataset.sprite===n");
            await Check("return !!$('.stats .trend') && $('#level').textContent!=='–'");
            await Run(@"[$$('.tile img').map(i=>[i.dataset.path?.length,i.src.length,i.naturalWidth]),pending.size]");
            await Check("stage.dispatchEvent(new WheelEvent('wheel',{bubbles:true,deltaY:100}));return current===1 && !!$('.gameGrid')");
            await SaveScreen("games");
            await Run(@"[$$('.gameCard>img').length,$$('.gameCard>img').filter(i=>i.naturalWidth).length]");
            await Check("const n0=$$('.gallery-scene').length;addGames([{name:'手工测试游戏',path:'@calc',kind:'app',glyph:'calc'}]);const n1=$$('.gallery-scene').length;state.manual=[];save();drawGames();return n1===n0+1");
            await Check("go(2);return !!canvas && !!$('.cyc-card')");
            await Check("const sk=canvas.addSketch({x:-180,y:-170});const ctrl=canvas.getSketchCtrl(sk);ctrl.addDemoStroke({tool:'highlighter',color:'#fbbf24',size:6,pts:[[55,115,1],[130,108,1],[210,118,1]]});ctrl.addDemoStroke({tool:'pen',color:'#1c212e',size:4.5,pts:[[60,120,0.9],[95,75,1.15],[135,125,0.95],[175,80,1.15],[215,120,0.85]]});ctrl.addDemoStroke({tool:'erase',size:16,pts:[[135,122],[145,105]]});ctrl.addDemoStroke({tool:'rect',color:'#2563eb',size:3.5,x1:255,y1:65,x2:430,y2:145});ctrl.addDemoStroke({tool:'text',x:285,y:92,color:'#1e3a8a',fontSize:19,text:'灵感草图 4.0'});ctrl.addDemoStroke({tool:'arrow',color:'#e11d48',size:3.5,x1:220,y1:110,x2:250,y2:105});ctrl.addDemoStroke({tool:'ellipse',color:'#7c3aed',size:3.5,x1:275,y1:175,x2:415,y2:250});ctrl.undo();const afterUndo=sk.strokes.length;ctrl.redo();canvas.addEdge(state.pages[2].data.cards[0],sk);ctrl.setFullscreen(true);const fsOk=!!$('.cyc-sketch-fs');ctrl.setFullscreen(false);return afterUndo===6 && sk.strokes.length===7 && fsOk && !$('.cyc-sketch-fs') && $$('.cyc-edge-vis').length===1");
            await SaveScreen("canvas");
            await Check("const a=$('.cyc-text');a.value='测试便签';a.dispatchEvent(new Event('input'));go(0);go(2);return $('.cyc-text').value==='测试便签' && $('.cyc-sketch-pad')!==null && $$('.cyc-edge-vis').length===1 && state.pages[2].data.cards.some(c=>c.type==='sketch' && c.strokes.length===7)");
            await Check("go(3);return $$('.prism-matrix-cell').length===9 && !!$('[data-mc=\"1\"]') && !!$('#mEditBtn')");
            await Check("$('[data-mc=\"1\"]').click();return $$('.prism-matrix-cell').length===12 && state.prefs.matrixCols===4 && state.prefs.matrixRows===3");
            await Check("$('#mEditBtn').click();const ed=!!$('.prism-matrix-stage.is-editing');$('#mEditBtn').click();return ed && !$('.prism-matrix-stage.is-editing')");
            await Run("$('#toast').classList.remove('show');const c=$$('.prism-matrix-cell')[5],b=window.prismEngine.inspect(c).base;window.prismEngine.setPointer(b.cx,b.cy,true);window.prismEngine.step(0.5);");
            await SaveScreen("matrix");
            await Check("$('[data-mc=\"-1\"]').click();window.prismEngine.setPointer(0,0,false);window.prismEngine.step(0.5);return $$('.prism-matrix-cell').length===9");
            await Check("go(0);settings();return !!$('.side') && $$('.theme-presets button').length===4 && !!$('.live-wall-card') && !!$('[data-wall=\"live\"]')");
            await SaveScreen("settings");
            await Run("closeDialog();state.prefs.wall='live';wallpaper();$('#toast').classList.remove('show');");
            await Task.Delay(650);
            await Check("return document.body.classList.contains('live-wall') && !!ctx.liveWallpaper && typeof ctx.liveWallpaper.running==='boolean'");
            await Run("call('wpPointer','move:0');void 0");
            await SaveScreen("live-overlay");
            using (var bmp = new Bitmap(Path.Combine(output, "live-overlay.png")))
            {
                Color centerPx = bmp.GetPixel(bmp.Width / 2, bmp.Height / 2);
                Color glassPx = bmp.GetPixel((int)(bmp.Width * 0.14), (int)(bmp.Height * 0.10));
                Color darkPx = bmp.GetPixel((int)(bmp.Width * 0.14), (int)(bmp.Height * 0.88));
                File.AppendAllText(Path.Combine(output, "results.txt"),
                    string.Format("live-alpha -> centerA={0} glassA={1} darkA={2} liveEngine={3}\r\n",
                        centerPx.A, glassPx.A, darkPx.A, await Run("JSON.stringify(ctx.liveWallpaper)")));
                if (centerPx.A != 0) throw new Exception("Live overlay center background was not transparent! Alpha=" + centerPx.A);
                if (glassPx.A < 40) throw new Exception("Live overlay glass panel alpha too low! Alpha=" + glassPx.A);
                if (darkPx.A < 180) throw new Exception("Live overlay dark turntable alpha too low! Alpha=" + darkPx.A);
            }
            await Check("go(2);return !!canvas && document.body.classList.contains('live-wall')");
            await SaveScreen("live-canvas");
            using (var cbmp = new Bitmap(Path.Combine(output, "live-canvas.png")))
            {
                // Sample a small 6x6 patch on open canvas space (grid dots are 1.7px wide every ~24px)
                int zeroAlphaCount = 0;
                int bx = cbmp.Width / 2, by = cbmp.Height - 140;
                for (int dy = 0; dy < 6; dy++)
                    for (int dx = 0; dx < 6; dx++)
                        if (cbmp.GetPixel(bx + dx, by + dy).A == 0) zeroAlphaCount++;
                File.AppendAllText(Path.Combine(output, "results.txt"), "live-canvas-alpha -> zeroPixels=" + zeroAlphaCount + "/36\r\n");
                if (zeroAlphaCount < 20) throw new Exception("Live canvas page still has opaque/white backdrop! zeroPixels=" + zeroAlphaCount);
            }
            await Run("go(0);state.prefs.wall='sakura';wallpaper();");
            await Task.Delay(350);
            await Check("return !document.body.classList.contains('live-wall')");
            await Check("settings(2);$('[data-filter=\"holo\"]').click();return document.documentElement.dataset.iconFilter==='holo' && $$('.filter-chips button').length===8");
            await SaveScreen("filters");
            await Check("$('[data-filter=\"normal\"]').click();return document.documentElement.dataset.iconFilter==='normal'");
            await Check("settings(1);return !!$('[data-pref=\"floatingRail\"]') && !!$('[data-pref=\"railAutoHide\"]') && !!$('[data-pref=\"hideSystemTaskbar\"]')");
            await Check("const c=$('[data-pref=\"clock\"]');c.click();return !state.prefs.clock && !$('.clock')");
            await Check("$('[data-pref=\"clock\"]').click();closeDialog();search();return !!$('.searchbox')");
            await Task.Delay(450);
            await Check("const a=$('.searchbox input');a.value='1920/1.5';a.dispatchEvent(new Event('input'));return !!$('.calc-row') && $('.calc-row b').textContent==='= 1280'");
            await SaveScreen("search-calc");
            await Check("const a=$('.searchbox input');a.value='计算器';a.dispatchEvent(new Event('input'));return !!$('.results .pickrow')");
            await Check("closeDialog();stage.dispatchEvent(new MouseEvent('dblclick',{bubbles:true}));return document.body.classList.contains('zen')");
            await Check("zen(false);window.savedCount=home().groups.length;organize();return true");
            await Task.Delay(500);
            await Check("return !!$('.org-list') && $$('.org-row').length>=1");
            await SaveScreen("organize");
            await Check("$('.primary',over).click();return home().groups.length>window.savedCount");
            await Check("undoLayout();return home().groups.length===window.savedCount");
            await Check("newGroup([],{x:680,y:420});$('[data-gsh=\"bubbles\"]',over).click();$('.primary',over).click();const ng=home().groups[0];const el=$('#floats .group[data-id=\"'+ng.id+'\"]');return home().groups.length===window.savedCount+1 && ng.shape==='bubbles' && !!state.layout[ng.id] && !!el && el.getBoundingClientRect().left>300 && el.getBoundingClientRect().left<900");
            await Check("createFreeSticker({x:760,y:260});$('[data-sh=\"polaroid\"]',over).click();$('#fsCreate',over).click();return $$('#floats .fw-sticker').length===1");
            await Check("state.widgets.push({id:uid(),type:'bubble',shape:'circle',size:72,item:toolItems()[0],x:0.46,y:0.62},{id:uid(),type:'bubble',shape:'pill',size:72,item:toolItems()[8],x:0.54,y:0.62});renderFreeWidgets();return $$('#floats .fw-bubble').length===2");
            await SaveScreen("free-widgets");
            await Check("state.widgets=[];renderFreeWidgets();undoLayout();return JSON.parse(localStorage.getItem('chengyu-v1')).pages[0].groups.length===window.savedCount && $$('#floats .free-widget').length===0");
            await Check("const g=firstGroup();const before=g.items.length;addTo(g,[{name:'测试新增项',path:'@task',kind:'tool',glyph:'stat',tone:3}]);const ok=g.items.length===before+1 && $('.group[data-id=\"'+g.id+'\"] .tile').textContent.includes('测试新增项');undoLayout();return ok");
            await Run("state.prefs.theme='dark';appearance();$('#toast').classList.remove('show');");
            await SaveScreen("night");
            await Run("state.prefs.theme='light';appearance();editLayout();");
            await Task.Delay(120);
            await Check("return !!layoutDraft && !!$('.reset')");
            await Run(@"window.dragPoint=$('.clock').getBoundingClientRect();[dragPoint.x,dragPoint.y,dragPoint.width,dragPoint.height]");
            int cx=Int32.Parse(await Run("Math.round(dragPoint.x+dragPoint.width/2)"));
            int cy=Int32.Parse(await Run("Math.round(dragPoint.y+dragPoint.height/2)"));
            await view.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",json.Serialize(new {type="mousePressed",button="left",buttons=1,clickCount=1,x=cx,y=cy}));
            await view.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",json.Serialize(new {type="mouseMoved",button="left",buttons=1,x=cx+190,y=cy+70}));
            await view.CoreWebView2.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent",json.Serialize(new {type="mouseReleased",button="left",buttons=0,clickCount=1,x=cx+190,y=cy+70}));
            await Task.Delay(120);
            await Run(@"[layoutDraft, $('#floats').childElementCount,$('.clock').getBoundingClientRect().x]");
            await Check("$('.selected',dock).click();return !layoutDraft && !!state.layout.clock && $('.clock').getBoundingClientRect().x>dragPoint.x+140");
            await Check("editLayout();$('.reset',dock).click();$('.selected',dock).click();return !state.layout.clock && $('.clock').getBoundingClientRect().x<dragPoint.x+3");
            await Run("localStorage.clear();");
            Bounds = new Rectangle(0,0,Math.Max(840,(int)(960*DeviceDpi/96.0)),Math.Max(560,(int)(620*DeviceDpi/96.0)));
            await SaveScreen("small");
            await Run(@"[innerWidth,innerHeight,$$('.lane').map(l=>[l.clientHeight,l.scrollHeight]), $('.player').getBoundingClientRect().bottom]");
            await Check("return $$('.lane').every(l=>l.scrollHeight<=l.clientHeight+2)");
            await Run("go(1)");await SaveScreen("smallgame");
            await Run("go(0)");
            Bounds=new Rectangle(0,0,1920,1080);await SaveScreen("laptop");
            await Run(@"[innerWidth,innerHeight,$$('.lane').map(l=>[l.clientHeight,l.scrollHeight]),$('#top').clientHeight,$('#top').scrollHeight]");
            var probe=Path.Combine(output,"LaunchProbe.exe");
            var marker=Path.Combine(output,"probe-result.txt");
            File.Delete(marker);
            if(!File.Exists(probe))throw new Exception("Please compile tests/LaunchProbe.cs first.");
            await Run("call('open',"+json.Serialize(probe)+");void 0");
            await Task.Delay(900);
            if(!File.Exists(marker))throw new Exception("Launching the probe failed.");
            string mapped=Path.Combine(output,"fixture");
            Directory.CreateDirectory(mapped);
            string file=Path.Combine(mapped,"文档 & 测试 #%.txt");
            File.WriteAllText(file,"fixture");
            await Run("home().groups.unshift(group('测试映射',[],"+json.Serialize(mapped)+"));go(0)");
            await Task.Delay(750);
            await Check("return itemsFor(home().groups[0]).length===1 && $('.group .tile').textContent.includes('文档 & 测试')");
            File.Delete(file);
            await Run("refreshMapped()");
            await Task.Delay(650);
            await Check("return itemsFor(home().groups[0]).length===0 && !!$('.group .addTile')");
            await Run("home().groups.shift();state.prefs.notes=true;state.note='跨启动验证';save()");
            secondRun=true;
            view.CoreWebView2.Reload();
            return;
        }catch(Exception ex){Fail(ex.ToString());}
    }
 }
}
