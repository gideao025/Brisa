// Ajustes do app (o UserDefaults da versão Mac), salvos em %LOCALAPPDATA%\Brisa\ajustes.json.
using System.Text.Json;

namespace Brisa;

sealed class Ajustes
{
    public static readonly string Pasta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Brisa");
    static string Arquivo => Path.Combine(Pasta, "ajustes.json");
    public static string ArquivoFoto => Path.Combine(Pasta, "foto-conta.img");

    public bool TemaClaro { get; set; }
    public bool SemRecomendacoes { get; set; }
    public double Zoom { get; set; } = 1;
    public string Idioma { get; set; } = "auto";
    public List<string> AbasOcultas { get; set; } = [];
    public int[]? Janela { get; set; }   // x, y, largura, altura, maximizada (0/1)

    public static Ajustes Atual { get; } = Carregar();

    static Ajustes Carregar()
    {
        Ajustes a;
        try { a = JsonSerializer.Deserialize<Ajustes>(File.ReadAllText(Arquivo)) ?? new(); }
        catch { a = new(); }   // primeira abertura ou arquivo estragado: começa do padrão
        // JSON válido ainda pode trazer valor fora do que o app aceita (editado à mão, versão antiga)
        a.Zoom = double.IsFinite(a.Zoom) ? Math.Clamp(a.Zoom, 0.5, 2.0) : 1;
        if (a.Idioma is not ("auto" or "pt" or "en" or "es")) a.Idioma = "auto";
        a.AbasOcultas = (a.AbasOcultas ?? []).Where(c => c != null).Distinct().ToList();
        if (a.Janela is not { Length: 5 } j || j[2] < 200 || j[3] < 200 || j[2] > 20000 || j[3] > 20000) a.Janela = null;
        return a;
    }

    // grava num arquivo ao lado e troca de uma vez: se faltar luz no meio, fica o último arquivo inteiro
    public void Salvar()
    {
        try
        {
            Directory.CreateDirectory(Pasta);
            var novo = Arquivo + ".novo";
            File.WriteAllText(novo, JsonSerializer.Serialize(this));
            File.Move(novo, Arquivo, overwrite: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // os ajustes desta sessão só não ficam salvos
    }
}
