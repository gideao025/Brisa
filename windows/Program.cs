// Brisa para Windows: um jeito calmo de assistir YouTube. Janela nativa (WinForms) com o youtube.com
// por baixo num WebView2 (o motor do Edge, que já vem no Windows), restilizado pelo web/estilo.css e
// com as regras do web/tela.js, os mesmos arquivos da versão Mac. Porte do fonte/main.swift.
// Não é afiliado ao YouTube nem ao Google.
using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Web;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using static Brisa.Textos;

namespace Brisa;

static class Programa
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new Janela());
    }
}

record Secao(string Nome, string Caminho);

sealed class Janela : Form
{
    const string SITE = "https://www.youtube.com";
    const string ABA_INICIAL = "/feed/subscriptions";
    // a aba Música é outro site (o YouTube Music): o "caminho" dela já é o endereço completo
    const string ABA_MUSICA = "https://music.youtube.com/";
    static readonly Secao[] SECOES =
    [
        new("Inscrições", "/feed/subscriptions"),
        new("Assistir mais tarde", "/playlist?list=WL"),
        new("Indicações", "/"),
        new("Histórico", "/feed/history"),
        new("Playlists", "/feed/playlists"),
        new("Canais", "/feed/channels"),
        new("Música", ABA_MUSICA),
    ];
    static string Endereco(string caminho) => caminho.StartsWith("https://") ? caminho : SITE + caminho;

    // hosts que abrem dentro do app; o resto vai pro navegador padrão
    static bool HostDeDentro(string? host)
    {
        if (string.IsNullOrEmpty(host)) return false;
        var h = host.ToLowerInvariant();
        string[] dentro = ["youtube.com", "google.com", "google.com.br", "gstatic.com", "googleusercontent.com",
                           "youtube-nocookie.com", "ytimg.com", "googlevideo.com", "gg.google.com"];
        return dentro.Any(d => h == d || h.EndsWith("." + d));
    }

    // Só sai do app endereço da web ou de e-mail: sem esse filtro, um link como youtube.com/redirect?q=file:///...
    // abriria qualquer programa ou arquivo do PC sem perguntar (a mesma falha corrigida na 1.0.1 do Mac).
    static void AbrirForaDoApp(Uri u)
    {
        if (u.Scheme is not ("http" or "https" or "mailto")) return;
        try { Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true }); } catch { }
    }

    static string Recurso(string nome)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome)!;
        return new StreamReader(s).ReadToEnd();
    }
    static readonly string CSS = Recurso("estilo.css") +
        // fonte do Windows no lugar da do Mac
        "\n:root{--tela-fonte:\"Segoe UI Variable Text\",\"Segoe UI\",system-ui,sans-serif;--tela-fonte-titulo:\"Segoe UI Variable Display\",\"Segoe UI\",system-ui,sans-serif}\n" +
        // modo teatro: o player usa a altura toda da janela (o Mac reserva 72 px pro título aparecer embaixo),
        // sem cortar a imagem; título e comentários ficam logo abaixo, ao rolar
        "html:not([tela-tela-cheia]):not([tela-cinema]) ytd-watch-flexy:not([fullscreen]) #full-bleed-container{" +
        "width:min(100%,calc(100vh * var(--ytd-watch-flexy-width-ratio,16) / var(--ytd-watch-flexy-height-ratio,9))) !important}\n" +
        // o degradê do topo esmaece a página atrás da barra de vidro do Mac; aqui a barra fica acima, e ele só escurecia o vídeo
        "body::before{display:none !important}\n";
    // o tela.js avisa o app pelo canal do WebKit; no WebView2 o canal é o chrome.webview
    static readonly string TELA_JS = Recurso("tela.js").Replace("window.webkit.messageHandlers.tela.postMessage(msg)", "window.chrome.webview.postMessage(msg)");

    static Ajustes A => Ajustes.Atual;

    // uma página do YouTube por aba: trocar de aba só troca qual página está à vista. web é sempre a da vista.
    readonly Dictionary<string, WebView2> paginas = [];
    readonly Dictionary<WebView2, string> scripts = [];
    WebView2 web = null!;
    string abaAtual = ABA_INICIAL;
    CoreWebView2Environment amb = null!;
    bool cinema, telaCheia;
    FormWindowState estadoAntesDaTelaCheia;

    readonly Panel barra = new() { Dock = DockStyle.Top };
    readonly Panel conteudo = new() { Dock = DockStyle.Fill };
    readonly List<Botao> abas = [];
    readonly Botao voltar, avancar, botaoCinema, botaoTema, botaoConta;
    readonly Panel caixaBusca = new() { Padding = new Padding(10, 0, 10, 0) };
    readonly TextBox busca = new() { BorderStyle = BorderStyle.None };
    readonly ContextMenuStrip menuConta = new() { ShowImageMargin = false };
    // só pra foto da conta: sem seguir redirecionamento (o host é conferido antes), resposta de até 2 MB, 10 s
    static readonly HttpClient http = new(new HttpClientHandler { AllowAutoRedirect = false })
    {
        Timeout = TimeSpan.FromSeconds(10),
        MaxResponseContentBufferSize = 2 * 1024 * 1024,
    };
    static bool HostDeFoto(string host) =>
        new[] { "ggpht.com", "googleusercontent.com", "ytimg.com" }.Any(d => host == d || host.EndsWith("." + d));
    int pedidoFoto;
    string fotoContaURL = "";

    Color Fundo => A.TemaClaro && abaAtual != ABA_MUSICA ? Color.FromArgb(245, 245, 247) : Color.FromArgb(10, 10, 13);
    Color Texto => A.TemaClaro && abaAtual != ABA_MUSICA ? Color.FromArgb(29, 29, 31) : Color.FromArgb(245, 245, 247);
    Color Realce => A.TemaClaro && abaAtual != ABA_MUSICA ? Color.FromArgb(226, 226, 232) : Color.FromArgb(44, 44, 50);

    public Janela()
    {
        Text = "Brisa";
        MinimumSize = new Size(820, 560);
        KeyPreview = true;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        RestaurarPosicao();

        voltar = new Botao("", Tr("Voltar")); voltar.Click += (_, _) => Voltar();
        avancar = new Botao("", Tr("Avançar")); avancar.Click += (_, _) => Avancar();
        botaoCinema = new Botao("", Tr("Modo cinema: só o vídeo na janela (Ctrl+Shift+C)")); botaoCinema.Click += (_, _) => AlternarCinema();
        botaoTema = new Botao("", Tr("Alternar modo claro e escuro")); botaoTema.Click += (_, _) => AlternarTema();
        botaoConta = new Botao("", Tr("Conta e ajustes"));
        botaoConta.Click += (_, _) => menuConta.Show(botaoConta, new Point(botaoConta.Width - menuConta.Width, botaoConta.Height));
        menuConta.Opening += (_, _) => MontarMenuConta();

        busca.PlaceholderText = Tr("Buscar no YouTube");
        busca.Font = new Font("Segoe UI", 10f);
        busca.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Buscar(); } };
        caixaBusca.Controls.Add(busca);
        caixaBusca.Click += (_, _) => busca.Focus();
        caixaBusca.Resize += (_, _) => AjustarBusca();
        barra.Controls.AddRange([voltar, avancar, botaoCinema, caixaBusca, botaoTema, botaoConta]);
        barra.Resize += (_, _) => PosicionarBarra();
        Controls.Add(conteudo);
        Controls.Add(barra);

        if (File.Exists(Ajustes.ArquivoFoto))
            try { botaoConta.Image = Redonda(File.ReadAllBytes(Ajustes.ArquivoFoto)); botaoConta.Text = ""; } catch { }

        MontarAbas();
        Load += async (_, _) => await Comecar();
        Resize += (_, _) => AvisarAlturaDaBarra();
        FormClosing += (_, _) => SalvarPosicao();
        LigarDepuracao();
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); MedirBarra(); }

    async Task Comecar()
    {
        MedirBarra();
        AplicarTema();
        // todas as páginas dividem os mesmos dados (login, cookies) e o mesmo processo do navegador
        amb = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Ajustes.Pasta, "WebView2"));
        web = await CriarPagina(ABA_INICIAL, navegar: false);
        Mostrar(web);
        await AvisarIdiomaAoYouTube();
        web.CoreWebView2.Navigate(Endereco(ABA_INICIAL));
        web.Focus();
    }

    // ---------- barra de cima ----------
    void MedirBarra()
    {
        float esc = DeviceDpi / 96f;
        barra.Height = (int)(48 * esc);
        int alto = (int)(34 * esc);
        foreach (var b in new[] { voltar, avancar, botaoCinema, botaoTema, botaoConta }) b.Size = new Size(alto + (int)(4 * esc), alto);
        foreach (var b in abas) b.Size = new Size(b.GetPreferredSize(Size.Empty).Width, alto);
        caixaBusca.Size = new Size((int)(240 * esc), alto);
        PosicionarBarra();
    }
    void AjustarBusca()
    {
        busca.Width = caixaBusca.ClientSize.Width - caixaBusca.Padding.Horizontal;
        busca.Location = new Point(caixaBusca.Padding.Left, (caixaBusca.Height - busca.Height) / 2);
    }
    // voltar/avançar à esquerda, abas no centro, o resto à direita
    void PosicionarBarra()
    {
        int m = (int)(8 * DeviceDpi / 96f), vao = m / 2;
        int Por(IEnumerable<Control> cs, int x) { foreach (var c in cs) { c.Location = new Point(x, (barra.Height - c.Height) / 2); x += c.Width + vao; } return x; }
        int fimEsquerda = Por([voltar, avancar], m);
        Control[] direita = [botaoCinema, caixaBusca, botaoTema, botaoConta];
        int largDireita = direita.Sum(c => c.Width + vao) - vao;
        int inicioDireita = barra.Width - m - largDireita;
        Por(direita, inicioDireita);
        int largAbas = abas.Sum(b => b.Width + vao) - vao;
        int x = Math.Max(fimEsquerda + m, Math.Min((barra.Width - largAbas) / 2, inicioDireita - m - largAbas));
        Por(abas, x);
    }

    List<Secao> AbasVisiveis => SECOES.Where(s => s.Caminho == ABA_INICIAL || !A.AbasOcultas.Contains(s.Caminho)).ToList();
    void MontarAbas()
    {
        foreach (var b in abas) { barra.Controls.Remove(b); b.Dispose(); }
        abas.Clear();
        foreach (var s in AbasVisiveis)
        {
            var b = new Botao(Tr(s.Nome), Tr(s.Nome), icone: false) { Tag = s.Caminho, Padding = new Padding(10, 0, 10, 0) };
            b.Click += (_, _) => NavegarAba(s.Caminho);
            abas.Add(b);
            barra.Controls.Add(b);
        }
        MedirBarra();
        AplicarTema();
    }
    void MarcarSecao()
    {
        foreach (var b in abas) b.Marcar((string)b.Tag! == abaAtual);
        var naVideo = web?.Source?.AbsolutePath == "/watch";
        botaoCinema.Enabled = naVideo;
        if (cinema && !naVideo) SairCinema();
        voltar.Enabled = web?.CanGoBack == true;
        avancar.Enabled = web?.CanGoForward == true;
    }

    // ---------- páginas por aba ----------
    async Task<WebView2> CriarPagina(string caminho, bool navegar = true)
    {
        var v = new WebView2 { Dock = DockStyle.Fill, Visible = false, DefaultBackgroundColor = Fundo };
        paginas[caminho] = v;
        conteudo.Controls.Add(v);
        await v.EnsureCoreWebView2Async(amb);
        var c = v.CoreWebView2;
        c.Settings.IsStatusBarEnabled = false;
        c.Settings.IsGeneralAutofillEnabled = false;
        c.Settings.IsPasswordAutosaveEnabled = false;
        c.Profile.PreferredColorScheme = A.TemaClaro ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Dark;
        v.ZoomFactor = A.Zoom;
        scripts[v] = await c.AddScriptToExecuteOnDocumentCreatedAsync(Script());
        // só chega mensagem do documento principal (iframes teriam que ser ligados um a um, e não são)
        c.WebMessageReceived += (_, e) => { if (v == web) Recebeu(e.Source, e.WebMessageAsJson); };
        c.NavigationStarting += (_, e) => Politica(c, e);
        c.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;   // janelas novas (target=_blank): YouTube e Google ficam aqui, o resto vai pro navegador
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u)) { if (HostDeDentro(u.Host)) c.Navigate(u.AbsoluteUri); else AbrirForaDoApp(u); }
        };
        c.HistoryChanged += (_, _) => { if (v == web) MarcarSecao(); };
        c.SourceChanged += (_, _) => { if (v == web) MarcarSecao(); };
        c.DOMContentLoaded += (_, _) => AvisarAlturaDaBarra(forcar: true, so: v);
        c.NavigationCompleted += async (_, _) =>
        {
            AvisarAlturaDaBarra(forcar: true, so: v);
            if (v != web) return;
            MarcarSecao();
            foreach (var t in new[] { 1500, 3500 }) { await Task.Delay(t); AtualizarFotoConta(); }
        };
        // botão de tela cheia do próprio player do YouTube
        c.ContainsFullScreenElementChanged += (_, _) => { if (v == web) TelaCheia(c.ContainsFullScreenElement); };
        c.ProcessFailed += (_, e) => { if (v == web && e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) c.Reload(); };
        v.ZoomFactorChanged += (_, _) => { if (v == web) MudarZoom(v.ZoomFactor); };   // Ctrl+roda do mouse
        v.KeyDown += (_, e) => { if (Atalho(e.KeyData)) e.Handled = true; };
        if (navegar) c.Navigate(Endereco(caminho));
        return v;
    }

    // As páginas de trás ficam escondidas, com memória mínima e congeladas (sem JavaScript nem CPU); voltam
    // sozinhas ao aparecer. A Música não congela, pra continuar tocando por trás.
    void Mostrar(WebView2 v)
    {
        v.Visible = true;
        v.BringToFront();
        if (v.CoreWebView2 != null) v.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        foreach (var (caminho, p) in paginas.Where(p => p.Value != v))
        {
            p.Visible = false;
            if (p.CoreWebView2 == null) continue;
            p.CoreWebView2.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
            if (caminho != ABA_MUSICA && !p.CoreWebView2.IsSuspended) _ = p.CoreWebView2.TrySuspendAsync();
        }
    }

    // cada aba tem a própria página. Clicar na aba em que já está volta pra página inicial dela.
    async void NavegarAba(string caminho)
    {
        if (cinema) SairCinema();
        if (caminho == abaAtual) { VoltarAoInicioDaAba(web, caminho); return; }
        if (abaAtual != ABA_MUSICA) PausarVideos(web);
        abaAtual = caminho;
        var v = paginas.TryGetValue(caminho, out var p) ? p : await CriarPagina(caminho);
        if (abaAtual != caminho) return;   // trocou de novo enquanto a página nascia
        web = v;
        Mostrar(v);
        AplicarTema();
        MarcarSecao();
        AvisarAlturaDaBarra(forcar: true, so: v);
        v.Focus();
    }
    async void VoltarAoInicioDaAba(WebView2 v, string caminho)
    {
        var c = v.CoreWebView2;
        if (c == null) return;
        var host = v.Source?.Host.ToLowerInvariant() ?? "";
        if (host == "youtube.com" || host.EndsWith(".youtube.com") && host != "music.youtube.com")
        {
            // por dentro do site, sem recarregar (telaNavegar no tela.js)
            var r = await c.ExecuteScriptWithResultAsync($"window.telaNavegar ? window.telaNavegar({JsonSerializer.Serialize(caminho)}) : false");
            if (r.Succeeded && r.ResultAsJson == "true") return;
        }
        c.Navigate(Endereco(caminho));
    }
    static void PausarVideos(WebView2 v) =>
        _ = v.CoreWebView2?.ExecuteScriptAsync("(function(){var p=document.getElementById('movie_player');if(p&&p.pauseVideo)p.pauseVideo();document.querySelectorAll('video').forEach(function(x){if(!x.paused)x.pause();});})()");

    // página congelada não roda script: acorda antes (tema, idioma e recomendações precisam chegar nela)
    void ParaTodas(string js)
    {
        foreach (var c in paginas.Values.Select(v => v.CoreWebView2).OfType<CoreWebView2>())
        {
            if (c.IsSuspended) c.Resume();
            _ = c.ExecuteScriptAsync(js);
        }
    }

    // estilo + tela.js no YouTube; no YouTube Music só some a barra de rolagem (o estilo do Brisa quebraria a página dele)
    string Script()
    {
        var textos = JsonSerializer.Serialize(DaPagina());
        return $$"""
            if (window.top === window) {
            if (/(^|\.)youtube\.com$/.test(location.hostname) && location.hostname !== 'music.youtube.com') {
            const TELA_CLARO = {{(A.TemaClaro ? "true" : "false")}};
            const TELA_SEM_REC = {{(A.SemRecomendacoes ? "true" : "false")}};
            const TELA_TEXTOS = {{textos}};
            const TELA_CSS = {{JsonSerializer.Serialize(CSS)}};
            // no Chromium este script roda antes de existir o <html>; o tela.js precisa dele (no WebKit ele já existe)
            const telaRodar = () => {
            {{TELA_JS}}
            };
            if (document.documentElement) telaRodar();
            else new MutationObserver((_, o) => { if (document.documentElement) { o.disconnect(); telaRodar(); } }).observe(document, { childList: true });
            }
            if (location.hostname === 'music.youtube.com') {
              const s = document.createElement('style');
              s.textContent = 'html, body, * { scrollbar-width: none !important; } ::-webkit-scrollbar { display: none !important; width: 0 !important; height: 0 !important; }';
              (document.head || document.documentElement).appendChild(s);
            }
            }
            """;
    }
    // tema, idioma e recomendações entram no script das próximas páginas; as abertas mudam na hora pelo tela.js
    async void TrocarScripts()
    {
        var novo = Script();
        foreach (var (v, id) in scripts.ToList())
        {
            if (v.CoreWebView2 == null) continue;
            v.CoreWebView2.RemoveScriptToExecuteOnDocumentCreated(id);
            scripts[v] = await v.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(novo);
        }
    }

    // ---------- navegação ----------
    void Politica(CoreWebView2 c, CoreWebView2NavigationStartingEventArgs e)
    {
        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) || u.Scheme is "about" or "blob" or "data") return;
        // link de fora que passa pelo /redirect do YouTube: abre o destino direto no navegador
        if (HostDeDentro(u.Host) && u.AbsolutePath == "/redirect")
        {
            if (Uri.TryCreate(HttpUtility.ParseQueryString(u.Query)["q"], UriKind.Absolute, out var fora)) { AbrirForaDoApp(fora); e.Cancel = true; }
            return;
        }
        // Shorts abre como vídeo normal
        if (HostDeDentro(u.Host) && u.AbsolutePath.StartsWith("/shorts/"))
        {
            var id = u.AbsolutePath["/shorts/".Length..].Split('/')[0];
            var valido = id.Length > 0 && id.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_');
            e.Cancel = true;
            c.Navigate(SITE + (valido ? "/watch?v=" + id : ABA_INICIAL));
            return;
        }
        if (!HostDeDentro(u.Host) && u.Scheme is "http" or "https") { AbrirForaDoApp(u); e.Cancel = true; }
    }

    void Voltar() { if (web?.CanGoBack == true) web.GoBack(); }
    void Avancar() { if (web?.CanGoForward == true) web.GoForward(); }
    void Abrir(string endereco) => web?.CoreWebView2?.Navigate(endereco);
    void Buscar()
    {
        var t = busca.Text.Trim();
        if (t.Length == 0) return;
        var q = Uri.EscapeDataString(t);
        Abrir(abaAtual == ABA_MUSICA ? ABA_MUSICA + "search?q=" + q : SITE + "/results?search_query=" + q);
        web.Focus();
    }

    // ---------- atalhos (Ctrl no lugar do ⌘ do Mac) ----------
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) => Atalho(keyData) || base.ProcessCmdKey(ref msg, keyData);
    bool Atalho(Keys k)
    {
        // o WebView2 espera a resposta deste evento: a ação roda logo depois, fora dele
        void Depois(Action a) => BeginInvoke(a);
        var tecla = k & Keys.KeyCode;
        var ctrl = (k & Keys.Modifiers) == Keys.Control;
        if (ctrl && tecla >= Keys.D1 && tecla <= Keys.D7) { var c = SECOES[tecla - Keys.D1].Caminho; Depois(() => NavegarAba(c)); return true; }
        switch (k)
        {
            case Keys.Control | Keys.F: case Keys.Control | Keys.L: Depois(() => { busca.Focus(); busca.SelectAll(); }); return true;
            case Keys.Control | Keys.OemOpenBrackets: Depois(Voltar); return true;
            case Keys.Control | Keys.OemCloseBrackets: Depois(Avancar); return true;
            case Keys.Control | Keys.R: case Keys.F5: Depois(() => web?.Reload()); return true;
            case Keys.Control | Keys.Shift | Keys.C: Depois(AlternarCinema); return true;
            case Keys.Control | Keys.Oemplus: case Keys.Control | Keys.Add: Depois(() => MudarZoom(A.Zoom + 0.1)); return true;
            case Keys.Control | Keys.OemMinus: case Keys.Control | Keys.Subtract: Depois(() => MudarZoom(A.Zoom - 0.1)); return true;
            case Keys.Control | Keys.D0: case Keys.Control | Keys.NumPad0: Depois(() => MudarZoom(1)); return true;
            case Keys.F11: Depois(() => TelaCheia(!telaCheia)); return true;
        }
        return false;
    }

    // ---------- zoom da interface ----------
    void MudarZoom(double z)
    {
        var novo = Math.Round(Math.Clamp(z, 0.5, 2.0), 1);
        if (novo == A.Zoom && paginas.Values.All(v => Math.Abs(v.ZoomFactor - novo) < 0.01)) return;
        A.Zoom = novo; A.Salvar();
        foreach (var v in paginas.Values) if (Math.Abs(v.ZoomFactor - novo) > 0.01) v.ZoomFactor = novo;
        AvisarAlturaDaBarra(forcar: true);
    }

    // ---------- colunas da grade pro CSS ----------
    // A barra do Windows fica acima da página (no Mac ela fica por cima, em vidro), então --tela-topo é 0.
    // Colunas pela largura: cartão de pelo menos 380 px, 40 px de vão, 56 px de margem de cada lado, de 1 a 6.
    string ultimoAviso = "";
    void AvisarAlturaDaBarra(bool forcar = false, WebView2? so = null)
    {
        if (web == null) return;
        var largura = conteudo.ClientSize.Width / (DeviceDpi / 96.0) / Math.Max(0.3, A.Zoom);
        var colunas = Math.Clamp((int)((largura - 112 + 40) / (380 + 40)), 1, 6);
        var aviso = colunas.ToString();
        if (!forcar && aviso == ultimoAviso) return;
        if (so == null) ultimoAviso = aviso;
        var js = "(function(){var s=document.getElementById('tela-topo');if(!s){s=document.createElement('style');s.id='tela-topo';(document.head||document.documentElement).appendChild(s);}" +
                 $"s.textContent=':root{{--tela-topo:0px !important;--tela-colunas:{colunas} !important}}';}})()";
        if (so != null) _ = so.CoreWebView2?.ExecuteScriptAsync(js); else ParaTodas(js);
    }

    // ---------- modo cinema e tela cheia ----------
    void AlternarCinema() { if (cinema) SairCinema(); else EntrarCinema(); }
    async void EntrarCinema()
    {
        if (web?.Source?.AbsolutePath != "/watch") return;
        var pagina = web;
        var r = await pagina.CoreWebView2.ExecuteScriptAsync("window.telaCinema ? window.telaCinema(true) : false");
        if (r != "true") return;
        // trocou de aba enquanto a página respondia: desfaz lá
        if (pagina != web) { _ = pagina.CoreWebView2.ExecuteScriptAsync("window.telaCinema && window.telaCinema(false)"); return; }
        cinema = true;
        barra.Visible = false;
        web.Focus();
    }
    void SairCinema()
    {
        cinema = false;
        barra.Visible = !telaCheia;
        _ = web?.CoreWebView2?.ExecuteScriptAsync("window.telaCinema && window.telaCinema(false)");
    }
    void TelaCheia(bool ligar)
    {
        if (ligar == telaCheia) return;
        telaCheia = ligar;
        if (ligar)
        {
            estadoAntesDaTelaCheia = WindowState;
            barra.Visible = false;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Normal;   // sem passar pelo Normal, o Windows não cobre a barra de tarefas
            WindowState = FormWindowState.Maximized;
        }
        else
        {
            FormBorderStyle = FormBorderStyle.Sizable;
            WindowState = estadoAntesDaTelaCheia;
            barra.Visible = !cinema;
        }
    }
    // avisos da página (tela.js): sair do cinema, tela cheia. Só aceita do YouTube em HTTPS (não do login do
    // Google nem do Music, que também abrem no app) e só as duas ações conhecidas, com o formato esperado.
    void Recebeu(string origem, string json)
    {
        if (!Uri.TryCreate(origem, UriKind.Absolute, out var u) || u.Scheme != "https" || !(u.Host == "www.youtube.com" || u.Host == "youtube.com")) return;
        if (json.Length > 1024) return;
        try
        {
            using var d = JsonDocument.Parse(json);
            if (d.RootElement.ValueKind != JsonValueKind.Object || !d.RootElement.TryGetProperty("acao", out var acao) || acao.ValueKind != JsonValueKind.String) return;
            switch (acao.GetString())
            {
                case "sairCinema": if (cinema) SairCinema(); break;
                case "telaCheia": TelaCheia(!telaCheia); break;
            }
        }
        catch (JsonException) { }
    }

    // ---------- tema claro / escuro ----------
    void AlternarTema()
    {
        A.TemaClaro = !A.TemaClaro; A.Salvar();
        TrocarScripts();
        ParaTodas($"window.telaTema && window.telaTema({(A.TemaClaro ? "true" : "false")})");
        AplicarTema();
    }
    // a aba Música é sempre escura, como o próprio YouTube Music
    void AplicarTema()
    {
        BackColor = barra.BackColor = conteudo.BackColor = Fundo;
        foreach (var b in Botoes()) { b.ForeColor = Texto; b.Realce = Realce; b.BackColor = Fundo; b.Invalidate(); }
        caixaBusca.BackColor = busca.BackColor = Realce;
        busca.ForeColor = Texto;
        botaoTema.Text = A.TemaClaro ? "" : "";   // o que o clique faz: lua no claro, sol no escuro
        if (botaoConta.Image != null) botaoConta.Text = "";
        menuConta.Renderer = new Pintor(Fundo, Texto, Realce);
        foreach (var v in paginas.Values)
        {
            v.DefaultBackgroundColor = Fundo;
            if (v.CoreWebView2 != null) v.CoreWebView2.Profile.PreferredColorScheme = A.TemaClaro ? CoreWebView2PreferredColorScheme.Light : CoreWebView2PreferredColorScheme.Dark;
        }
        Dwm.Pintar(Handle, Fundo, Texto, escura: !(A.TemaClaro && abaAtual != ABA_MUSICA));
    }
    IEnumerable<Botao> Botoes() => new[] { voltar, avancar, botaoCinema, botaoTema, botaoConta }.Concat(abas);

    // ---------- menu da conta (com os ajustes do app) ----------
    void MontarMenuConta()
    {
        var m = menuConta.Items;
        m.Clear();
        ToolStripMenuItem Item(string t, Action? a = null, bool marcado = false)
        {
            var i = new ToolStripMenuItem(t) { Checked = marcado, ForeColor = Texto };
            if (a != null) i.Click += (_, _) => a(); else i.Enabled = false;
            return i;
        }
        ToolStripMenuItem Sub(string t, params ToolStripItem[] itens)
        {
            var i = new ToolStripMenuItem(t) { ForeColor = Texto };
            i.DropDownItems.AddRange(itens);
            return i;
        }
        m.Add(Item(Tr("Conta do YouTube")));
        m.Add(Item(Tr("Entrar na conta do Google"), () => Abrir("https://accounts.google.com/ServiceLogin?service=youtube&continue=" +
            Uri.EscapeDataString("https://www.youtube.com/signin?action_handle_signin=true&next=%2Ffeed%2Fsubscriptions"))));
        m.Add(Item(Tr("Trocar de conta"), () => Abrir(SITE + "/channel_switcher")));
        m.Add(Item(Tr("Notificações"), () => _ = web.CoreWebView2.ExecuteScriptAsync("document.querySelector('ytd-notification-topbar-button-renderer button, #notification-button button')?.click()")));
        m.Add(Item(Tr("Configurações do YouTube"), () => Abrir(SITE + "/account")));
        m.Add(Item(Tr("Sair da conta"), () => Abrir(SITE + "/logout")));
        m.Add(new ToolStripSeparator());
        m.Add(Item(Tr("Ajustes do app")));
        m.Add(Sub(Tr("Abas na barra"), SECOES.Select(s =>
        {
            var fixa = s.Caminho == ABA_INICIAL;
            var i = Item(Tr(s.Nome), fixa ? null : () => AlternarAba(s.Caminho), fixa || !A.AbasOcultas.Contains(s.Caminho));
            if (fixa) i.ToolTipText = Tr("Inscrições fica sempre na barra");
            return (ToolStripItem)i;
        }).ToArray()));
        m.Add(Sub(Tr("Tema"),
            Item(Tr("Escuro"), () => { if (A.TemaClaro) AlternarTema(); }, !A.TemaClaro),
            Item(Tr("Claro"), () => { if (!A.TemaClaro) AlternarTema(); }, A.TemaClaro)));
        m.Add(Sub(Tr("Idioma"), new ToolStripItem[] { Item(Tr("Automático (do Windows)"), () => EscolherIdioma("auto"), A.Idioma == "auto"), new ToolStripSeparator() }
            .Concat(Idiomas.Select(i => (ToolStripItem)Item(i.Nome, () => EscolherIdioma(i.Codigo), A.Idioma == i.Codigo))).ToArray()));
        m.Add(Item(Tr("Recomendações ao lado dos comentários"), AlternarRecomendacoes, !A.SemRecomendacoes));
        m.Add(Sub(Tr("Tamanho da interface"),
            Item(string.Format(Tr("Tamanho: {0}%"), (int)Math.Round(A.Zoom * 100))),
            new ToolStripSeparator(),
            Item(Tr("Aumentar (Ctrl +)"), () => MudarZoom(A.Zoom + 0.1)),
            Item(Tr("Diminuir (Ctrl −)"), () => MudarZoom(A.Zoom - 0.1)),
            Item(Tr("Tamanho normal (Ctrl 0)"), () => MudarZoom(1))));
    }
    void AlternarAba(string caminho)
    {
        if (!A.AbasOcultas.Remove(caminho)) A.AbasOcultas.Add(caminho);
        A.Salvar();
        if (A.AbasOcultas.Contains(abaAtual)) NavegarAba(ABA_INICIAL);   // escondeu a aba em que estava
        MontarAbas();
        MarcarSecao();
    }
    void AlternarRecomendacoes()
    {
        A.SemRecomendacoes = !A.SemRecomendacoes; A.Salvar();
        TrocarScripts();
        ParaTodas($"window.telaRecomendacoes && window.telaRecomendacoes({(A.SemRecomendacoes ? "false" : "true")})");
    }

    // ---------- idioma ----------
    async void EscolherIdioma(string escolha)
    {
        if (escolha == A.Idioma) return;
        A.Idioma = escolha; A.Salvar();
        TrocarScripts();
        ParaTodas($"window.telaIdioma && window.telaIdioma({JsonSerializer.Serialize(DaPagina())})");
        voltar.Dica(Tr("Voltar")); avancar.Dica(Tr("Avançar"));
        botaoCinema.Dica(Tr("Modo cinema: só o vídeo na janela (Ctrl+Shift+C)"));
        botaoTema.Dica(Tr("Alternar modo claro e escuro")); botaoConta.Dica(Tr("Conta e ajustes"));
        busca.PlaceholderText = Tr("Buscar no YouTube");
        MontarAbas();
        MarcarSecao();
        await AvisarIdiomaAoYouTube();
        // a aba Música só recarrega se estiver à vista, pra não cortar a música tocando por trás
        foreach (var (c, v) in paginas) if (c != ABA_MUSICA || v == web) v.Reload();
    }
    // O YouTube guarda o idioma da interface no cookie PREF (hl=...). Com um idioma escolhido na mão, o Brisa grava
    // o mesmo ali, pra os botões do YouTube e do YouTube Music seguirem o app. No Automático, tira o hl.
    async Task AvisarIdiomaAoYouTube()
    {
        var regiao = System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName;
        string? hl = A.Idioma switch
        {
            "pt" => "pt",
            "en" => regiao == "GB" ? "en-GB" : "en",
            "es" => regiao == "ES" ? "es" : "es-419",
            _ => null,
        };
        var loja = web.CoreWebView2.CookieManager;
        var atual = (await loja.GetCookiesAsync(SITE)).FirstOrDefault(c => c.Name == "PREF");
        var partes = (atual?.Value ?? "").Split('&', StringSplitOptions.RemoveEmptyEntries).Where(p => !p.StartsWith("hl=")).ToList();
        if (hl != null) partes.Add("hl=" + hl);
        var valor = string.Join("&", partes);
        if ((atual?.Value ?? "") == valor) return;
        var novo = loja.CreateCookie("PREF", valor, ".youtube.com", "/");
        novo.IsSecure = true;
        novo.Expires = DateTime.Now.AddYears(2);
        loja.AddOrUpdateCookie(novo);
    }

    // ---------- foto da conta no botão do canto ----------
    // a foto vem da própria página: os dados do botão de conta do cabeçalho do YouTube (escondido no app)
    async void AtualizarFotoConta()
    {
        if (web?.CoreWebView2 == null || abaAtual == ABA_MUSICA) return;
        const string js = """
            (function(){var r=document.querySelector('ytd-topbar-menu-button-renderer');var t=r&&r.data&&r.data.avatar&&r.data.avatar.thumbnails;
            if(t&&t.length)return t[t.length-1].url;var i=document.querySelector('#avatar-btn img');if(i&&i.src)return i.src;
            return document.querySelector('ytd-masthead a[href*="ServiceLogin"], #buttons a[href*="ServiceLogin"]')?'SAIU':'';})()
            """;
        string? url;
        try { url = JsonSerializer.Deserialize<string>(await web.CoreWebView2.ExecuteScriptAsync(js)); } catch { return; }
        if (string.IsNullOrEmpty(url)) return;
        var pedido = ++pedidoFoto;   // resposta de um pedido antigo (outra conta, ou já saiu) é jogada fora
        if (url == "SAIU")   // sem conta: volta o ícone padrão
        {
            fotoContaURL = "";
            try { File.Delete(Ajustes.ArquivoFoto); } catch { }
            botaoConta.Image = null; botaoConta.Text = "";
            return;
        }
        if (url.StartsWith("//")) url = "https:" + url;
        if (url == fotoContaURL || !Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme != "https" || !HostDeFoto(u.Host)) return;
        try
        {
            var dados = await http.GetByteArrayAsync(u);
            if (pedido != pedidoFoto) return;
            botaoConta.Image = Redonda(dados);
            botaoConta.Text = "";
            fotoContaURL = url;   // só marca depois que chegou: se a rede falhar, a próxima página tenta de novo
            Directory.CreateDirectory(Ajustes.Pasta);
            File.WriteAllBytes(Ajustes.ArquivoFoto, dados);
        }
        catch (Exception e) when (e is HttpRequestException or ArgumentException or IOException or TaskCanceledException) { }
    }
    Bitmap Redonda(byte[] dados)
    {
        using var ms = new MemoryStream(dados);
        // lê só o cabeçalho antes: imagem pequena no arquivo e enorme em pixels não chega a ser decodificada
        using var img = Image.FromStream(ms, useEmbeddedColorManagement: false, validateImageData: false);
        if ((long)img.Width * img.Height > 2048L * 2048) throw new ArgumentException("foto grande demais");
        int lado = (int)(24 * DeviceDpi / 96f);
        var r = new Bitmap(lado, lado);
        using var g = Graphics.FromImage(r);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        using var caminho = new GraphicsPath();
        caminho.AddEllipse(0, 0, lado - 1, lado - 1);
        g.SetClip(caminho);
        g.DrawImage(img, 0, 0, lado, lado);
        return r;
    }

    // ---------- posição da janela, salva entre aberturas ----------
    void RestaurarPosicao()
    {
        var j = A.Janela;
        var area = j is { Length: 5 } ? new Rectangle(j[0], j[1], j[2], j[3]) : Rectangle.Empty;
        if (area.Width > 0 && Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(area)))
        {
            StartPosition = FormStartPosition.Manual;
            Bounds = area;
            if (j![4] == 1) WindowState = FormWindowState.Maximized;
        }
        else
        {
            StartPosition = FormStartPosition.CenterScreen;
            var tela = Screen.PrimaryScreen!.WorkingArea;
            Size = new Size(Math.Min(1440, tela.Width - 80), Math.Min(900, tela.Height - 80));
        }
    }
    void SalvarPosicao()
    {
        var b = WindowState == FormWindowState.Normal && !telaCheia ? Bounds : RestoreBounds;
        A.Janela = [b.X, b.Y, b.Width, b.Height, WindowState == FormWindowState.Maximized && !telaCheia ? 1 : 0];
        A.Salvar();
    }

    // ---------- modo de teste: só liga com YT_DEPURAR=<pasta> no ambiente ----------
    // <pasta>/comando.js roda na página e a resposta vai pra resultado.txt; <pasta>/foto vira foto.png da página;
    // <pasta>/janela vira janela.png da janela inteira; ir.txt abre o endereço; aba.txt troca de aba.
    // Fica fora do build Release (o .exe do dia a dia): roda JavaScript na sua sessão logada e copia a tela.
    void LigarDepuracao()
    {
#if DEBUG
        var pasta = Environment.GetEnvironmentVariable("YT_DEPURAR");
        if (string.IsNullOrEmpty(pasta)) return;
        string P(string n) => Path.Combine(pasta, n);
        string? Pegar(string n) { if (!File.Exists(P(n))) return null; var s = File.ReadAllText(P(n)).Trim(); File.Delete(P(n)); return s; }
        var relogio = new System.Windows.Forms.Timer { Interval = 1000 };
        relogio.Tick += async (_, _) =>
        {
            if (web?.CoreWebView2 == null) return;
            if (Pegar("ir.txt") is { } ir) Abrir(ir);
            if (Pegar("aba.txt") is { } aba) NavegarAba(aba);
            if (Pegar("comando.js") is { } cmd)
                File.WriteAllText(P("resultado.txt"), await web.CoreWebView2.ExecuteScriptAsync(cmd));
            if (Pegar("foto") != null)
            {
                using var f = File.Create(P("foto.png"));
                await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f);
            }
            if (Pegar("janela") != null)
            {
                using var bmp = new Bitmap(Width, Height);
                using (var g = Graphics.FromImage(bmp)) g.CopyFromScreen(Location, Point.Empty, Size);
                bmp.Save(P("janela.png"), ImageFormat.Png);
            }
            if (Pegar("estado") != null)
                File.WriteAllLines(P("estado.txt"), paginas.Select(p => $"{p.Key} | url={p.Value.Source} | vista={p.Value == web}").Prepend($"abaAtual={abaAtual} cinema={cinema} zoom={A.Zoom}"));
        };
        relogio.Start();
#endif
    }
}

// botão chato da barra: ícone (fonte de símbolos do Windows) ou texto, sem roubar o foco da página
sealed class Botao : Button
{
    static readonly string FonteIcones = FontFamily.Families.Any(f => f.Name == "Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    static readonly ToolTip dicas = new();
    public Color Realce = Color.FromArgb(44, 44, 50);
    bool marcado, sobre;
    public void Marcar(bool m) { marcado = m; Invalidate(); }

    public Botao(string texto, string dica, bool icone = true)
    {
        SetStyle(ControlStyles.Selectable, false);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Text = texto;
        Font = icone ? new Font(FonteIcones, 11f) : new Font("Segoe UI", 10f);
        Margin = new Padding(2, 0, 2, 0);
        AccessibleName = dica;
        Cursor = Cursors.Hand;
        Dica(dica);
    }
    public void Dica(string t) { AccessibleName = t; dicas.SetToolTip(this, t); }
    protected override void OnMouseEnter(EventArgs e) { sobre = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { sobre = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);
        if (marcado || (sobre && Enabled))
        {
            int raio = Height / 2;
            using var caminho = new GraphicsPath();
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            caminho.AddArc(r.X, r.Y, raio, raio, 180, 90);
            caminho.AddArc(r.Right - raio, r.Y, raio, raio, 270, 90);
            caminho.AddArc(r.Right - raio, r.Bottom - raio, raio, raio, 0, 90);
            caminho.AddArc(r.X, r.Bottom - raio, raio, raio, 90, 90);
            caminho.CloseFigure();
            using var pincel = new SolidBrush(Realce);
            g.FillPath(pincel, caminho);
        }
        if (Image != null) g.DrawImage(Image, (Width - Image.Width) / 2, (Height - Image.Height) / 2);
        var cor = Enabled ? ForeColor : Color.FromArgb(90, ForeColor);
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, cor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
    }
    public override Size GetPreferredSize(Size proposed)
    {
        var t = TextRenderer.MeasureText(Text, Font, Size.Empty, TextFormatFlags.NoPadding);
        return new Size(t.Width + Padding.Horizontal + 8, Height);
    }
}

// menu da conta nas cores do tema
sealed class Pintor(Color fundo, Color texto, Color realce) : ToolStripProfessionalRenderer(new Cores(fundo, realce))
{
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = e.Item.Enabled ? texto : Color.FromArgb(130, texto);
        base.OnRenderItemText(e);
    }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = texto; base.OnRenderArrow(e); }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        var r = e.ImageRectangle;
        using var caneta = new Pen(texto, 1.6f);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.DrawLines(caneta, [new(r.Left + r.Width / 4, r.Top + r.Height / 2), new(r.Left + r.Width * 5 / 12, r.Bottom - r.Height / 3), new(r.Right - r.Width / 4, r.Top + r.Height / 3)]);
    }
}
sealed class Cores(Color fundo, Color realce) : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => fundo;
    public override Color ImageMarginGradientBegin => fundo;
    public override Color ImageMarginGradientMiddle => fundo;
    public override Color ImageMarginGradientEnd => fundo;
    public override Color MenuBorder => realce;
    public override Color MenuItemBorder => realce;
    public override Color MenuItemSelected => realce;
    public override Color MenuItemSelectedGradientBegin => realce;
    public override Color MenuItemSelectedGradientEnd => realce;
    public override Color SeparatorDark => realce;
    public override Color SeparatorLight => realce;
    public override Color CheckBackground => fundo;
    public override Color CheckSelectedBackground => realce;
    public override Color CheckPressedBackground => realce;
}

// barra de título da janela na cor do app (Windows 11; no 10 só o modo escuro pega)
static class Dwm
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int valor, int tamanho);
    static int Cor(Color c) => c.R | c.G << 8 | c.B << 16;
    public static void Pintar(IntPtr janela, Color fundo, Color texto, bool escura)
    {
        int e = escura ? 1 : 0, f = Cor(fundo), t = Cor(texto);
        DwmSetWindowAttribute(janela, 20, ref e, 4);   // DWMWA_USE_IMMERSIVE_DARK_MODE
        DwmSetWindowAttribute(janela, 35, ref f, 4);   // DWMWA_CAPTION_COLOR
        DwmSetWindowAttribute(janela, 36, ref t, 4);   // DWMWA_TEXT_COLOR
    }
}
