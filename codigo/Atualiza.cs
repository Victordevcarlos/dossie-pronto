// Atualização pelo GitHub: "latest" é a última release publicada (rascunho e pré-lançamento não contam).
// versao.txt: linha 1 = versão, linha 2 = SHA-256 do instalador, demais linhas = novidades mostradas às pessoas.
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;

class Nova { public string Versao, Hash, Novidades; }

static class Atualiza
{
#if TESTE
    const string Base = "http://127.0.0.1:8099/";
#else
    const string Base = "https://github.com/Victordevcarlos/dossie-pronto/releases/latest/download/";
#endif
    const string Arquivo = "Instalar-Dossie-Pronto.exe";

    static WebClient Web()
    {
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2, exigido pelo GitHub
        var w = new WebClient { Encoding = Encoding.UTF8 };
        w.Headers[HttpRequestHeader.UserAgent] = "DossiePronto/" + Programa.Versao;
        return w;
    }

    /// A versão nova, ou null se esta já é a última. Lança WebException sem internet.
    public static Nova Procura()
    {
        string t;
        using (var w = Web()) t = w.DownloadString(Base + "versao.txt?" + DateTime.UtcNow.Ticks);
        var l = t.Trim(new[] { '\uFEFF' }).Replace("\r", "").Split(new[] { '\n' });
        Version la;
        if (l.Length < 2 || !Version.TryParse(l[0].Trim(), out la) || la <= new Version(Programa.Versao)) return null;
        return new Nova { Versao = l[0].Trim(), Hash = l[1].Trim(), Novidades = string.Join("\n", l.Skip(2)).Trim() };
    }

    /// Baixa o instalador e confere se chegou inteiro. Devolve o caminho.
    public static string Baixa(Nova n)
    {
        string pasta = Path.Combine(Path.GetTempPath(), "dossie-pronto-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        string exe = Path.Combine(pasta, Arquivo);
        using (var w = Web()) w.DownloadFile(Base + Arquivo, exe);
        string h;
        using (var s = SHA256.Create()) using (var f = File.OpenRead(exe)) h = BitConverter.ToString(s.ComputeHash(f)).Replace("-", "");
        if (!h.Equals(n.Hash, StringComparison.OrdinalIgnoreCase)) { File.Delete(exe); throw new Falha("O arquivo chegou incompleto. Tente de novo."); }
        return exe;
    }
}
