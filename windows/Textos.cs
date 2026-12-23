// Textos do app em cada idioma (porte do fonte/Textos.swift). A chave é o texto em português.
// Idioma: o escolhido nos ajustes do app ou, no Automático, o do Windows (pt, es; qualquer outro vira inglês).
using System.Globalization;

namespace Brisa;

static class Textos
{
    public static readonly (string Codigo, string Nome)[] Idiomas = [("pt", "Português"), ("en", "English"), ("es", "Español")];

    public static string Atual
    {
        get
        {
            var escolha = Ajustes.Atual.Idioma;
            if (escolha is "pt" or "en" or "es") return escolha;
            var doWindows = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return doWindows is "pt" or "es" ? doWindows : "en";
        }
    }

    public static string Tr(string pt) => Atual switch
    {
        "en" => Traducoes.TryGetValue(pt, out var t) ? t.En : pt,
        "es" => Traducoes.TryGetValue(pt, out var t) ? t.Es : pt,
        _ => pt,
    };

    static readonly Dictionary<string, (string En, string Es)> Traducoes = new()
    {
        // abas
        ["Inscrições"] = ("Subscriptions", "Suscripciones"),
        ["Assistir mais tarde"] = ("Watch later", "Ver más tarde"),
        ["Indicações"] = ("Recommended", "Recomendados"),
        ["Histórico"] = ("History", "Historial"),
        ["Playlists"] = ("Playlists", "Listas"),
        ["Canais"] = ("Channels", "Canales"),
        ["Música"] = ("Music", "Música"),
        ["Inscrições fica sempre na barra"] = ("Subscriptions always stays in the bar", "Suscripciones siempre queda en la barra"),
        // barra de cima
        ["Voltar"] = ("Back", "Atrás"),
        ["Avançar"] = ("Forward", "Adelante"),
        ["Buscar no YouTube"] = ("Search YouTube", "Buscar en YouTube"),
        ["Modo cinema: só o vídeo na janela (Ctrl+Shift+C)"] = ("Cinema mode: just the video in the window (Ctrl+Shift+C)", "Modo cine: solo el video en la ventana (Ctrl+Shift+C)"),
        ["Alternar modo claro e escuro"] = ("Switch between light and dark mode", "Cambiar entre modo claro y oscuro"),
        ["Conta e ajustes"] = ("Account and settings", "Cuenta y ajustes"),
        // menu da conta
        ["Conta do YouTube"] = ("YouTube account", "Cuenta de YouTube"),
        ["Entrar na conta do Google"] = ("Sign in with Google", "Iniciar sesión con Google"),
        ["Trocar de conta"] = ("Switch account", "Cambiar de cuenta"),
        ["Notificações"] = ("Notifications", "Notificaciones"),
        ["Configurações do YouTube"] = ("YouTube settings", "Configuración de YouTube"),
        ["Sair da conta"] = ("Sign out", "Cerrar sesión"),
        // ajustes do app
        ["Ajustes do app"] = ("App settings", "Ajustes de la app"),
        ["Abas na barra"] = ("Tabs in the bar", "Pestañas en la barra"),
        ["Tema"] = ("Theme", "Tema"),
        ["Escuro"] = ("Dark", "Oscuro"),
        ["Claro"] = ("Light", "Claro"),
        ["Recomendações ao lado dos comentários"] = ("Recommendations next to comments", "Recomendaciones junto a los comentarios"),
        ["Tamanho: {0}%"] = ("Size: {0}%", "Tamaño: {0}%"),
        ["Aumentar (Ctrl +)"] = ("Zoom in (Ctrl +)", "Ampliar (Ctrl +)"),
        ["Diminuir (Ctrl −)"] = ("Zoom out (Ctrl −)", "Reducir (Ctrl −)"),
        ["Tamanho normal (Ctrl 0)"] = ("Actual size (Ctrl 0)", "Tamaño real (Ctrl 0)"),
        ["Tamanho da interface"] = ("Interface size", "Tamaño de la interfaz"),
        ["Idioma"] = ("Language", "Idioma"),
        ["Automático (do Windows)"] = ("Automatic (Windows language)", "Automático (idioma de Windows)"),
    };

    // textos que aparecem dentro da página (modo cinema e "A seguir"), entregues ao tela.js
    public static Dictionary<string, string> DaPagina() => Atual switch
    {
        "en" => new() { ["aSeguir"] = "Up next", ["sair"] = "Exit cinema mode (Esc)", ["voltar"] = "Back 10 seconds (←)", ["tocar"] = "Play or pause (space)", ["avancar"] = "Forward 10 seconds (→)" },
        "es" => new() { ["aSeguir"] = "A continuación", ["sair"] = "Salir del modo cine (Esc)", ["voltar"] = "Atrás 10 segundos (←)", ["tocar"] = "Reproducir o pausar (espacio)", ["avancar"] = "Adelante 10 segundos (→)" },
        _ => new() { ["aSeguir"] = "A seguir", ["sair"] = "Sair do modo cinema (Esc)", ["voltar"] = "Voltar 10 segundos (←)", ["tocar"] = "Tocar ou pausar (espaço)", ["avancar"] = "Avançar 10 segundos (→)" },
    };
}
