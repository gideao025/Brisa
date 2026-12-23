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
        try { return JsonSerializer.Deserialize<Ajustes>(File.ReadAllText(Arquivo)) ?? new(); }
        catch { return new(); }   // primeira abertura ou arquivo estragado: começa do padrão
    }

    public void Salvar()
    {
        try
        {
            Directory.CreateDirectory(Pasta);
            File.WriteAllText(Arquivo, JsonSerializer.Serialize(this));
        }
        catch (IOException) { }   // disco cheio ou arquivo preso: os ajustes desta sessão só não ficam salvos
    }
}
