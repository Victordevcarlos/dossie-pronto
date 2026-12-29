// Regras do dossiê (ordem COMPRADOR, FORMULARIOS, IMOVEL, VENDEDOR, EXTRATOS) e chamada do Filee. Não altera os originais.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

class Doc
{
    public string Caminho, Parte, Chave, Aviso, Motivo;
    public bool Entra = true;
    public string Nome { get { return Path.GetFileName(Caminho); } }
}

class Cliente
{
    public string Pasta, Nome, Corretor, Local = "";
    public DateTime? Feito; // data do dossiê, lida uma vez: na rede cada consulta custa
    public void VeDossie() { Feito = File.Exists(Dossie) ? File.GetLastWriteTime(Dossie) : (DateTime?)null; }
    public string Dossie { get { return Path.Combine(Pasta, Nome + " - DOSSIE.pdf"); } }
}

class Falha : Exception { public Falha(string m) : base(m) { } }

static class Motor
{
    public static readonly string[] Partes = { "COMPRADOR", "FORMULARIOS", "IMOVEL", "VENDEDOR", Extratos };
    public const string Extratos = "EXTRATOS"; // opcional: não ter não é aviso, e sozinha não faz uma pasta ser de cliente
    static readonly string[] Aceitos = { ".pdf", ".jpg", ".jpeg", ".png" };

    class Regra { public Regex R; public int Tipo; }
    static Regra[] R(params object[] p)
    {
        var l = new List<Regra>();
        for (int i = 0; i < p.Length; i += 2)
            l.Add(new Regra { R = new Regex("^(" + p[i] + ")$"), Tipo = (int)p[i + 1] });
        return l.ToArray();
    }
    static readonly Dictionary<string, Regra[]> Regras = new Dictionary<string, Regra[]>
    {
        { "COMPRADOR", R("DEP|DEPENDENTE", 3, "CERT.*|NASC|NASCIMENTO|CASAMENTO|CASA|DIVORCIO|PACTO", 2, "CPF|RG|CNH|ID|IDENTIDADE", 1,
            "CC|CONTRACHEQUE|HOLERITE|LABORE|PGDAS|DEFIS|EXTRATO.*|CTPS|IR|IRPF|RECIBO|FGTS|DECL.*|PIS|NIS", 4, "END|ENDERECO", 5) },
        { "FORMULARIOS", R("CADASTRO|FICHA", 1, "CONTA", 2, @"MO\d.*|DAMP.*|MIP", 3, "DECL.*", 4, "CARTA", 5, "SIMULACAO|RESUMO", 6) },
        { "IMOVEL", R("MAT|MATRICULA|INTEIRO", 1, "ALVARA|ALV", 2, "ART|RRT|CREA|CAU", 3, "HABITE|HABITESE|CCO", 4, "SCPO.*|CNO", 5,
            "PROJETO|PLANTA|PCI|DECLARAC.*", 6, "LAUDO", 7, "SEGURO|RCPM", 8) },
        { "VENDEDOR", R("PROCURACAO|PROCURADOR", 5, "CNPJ|QSA|CONTRATO|ALTERACAO|JUCEG|CRF|CND|SIMPLIFICADA", 3,
            "CERT.*|NASC|NASCIMENTO|CASAMENTO|DIVORCIO|PACTO", 2, "CPF|RG|CNH|ID|IDENTIDADE", 1, "CONTA", 4) },
        { Extratos, R() },
    };

    public static string Limpa(string t)
    {
        var b = new StringBuilder();
        foreach (char c in t.Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) b.Append(char.ToUpperInvariant(c));
        return b.ToString();
    }
    static string[] Palavras(string t) { return Regex.Split(Limpa(t), "[^A-Z0-9]+").Where(w => w != "").ToArray(); }

    static string ParteDe(string pasta)
    {
        string n = Limpa(Path.GetFileName(pasta));
        return Partes.FirstOrDefault(p => n.StartsWith(p.Substring(0, 5), StringComparison.Ordinal));
    }

    static bool EhDossie(string nome) { return Regex.IsMatch(Limpa(nome), @"^DOSSIE|- DOSSIE( - COMPRIMIDO)?\.PDF$"); }

    // ----- clientes -----

    public static Cliente NovoCliente(string pasta)
    {
        string n = Path.GetFileName(pasta.TrimEnd('\\', '/'));
        var m = Regex.Match(n, @"^(.+?)\s*-\s*([^-]*)$", RegexOptions.RightToLeft);
        return m.Success && m.Groups[1].Value.Trim() != ""
            ? new Cliente { Pasta = pasta, Nome = m.Groups[1].Value.Trim(), Corretor = m.Groups[2].Value.Trim() }
            : new Cliente { Pasta = pasta, Nome = n, Corretor = "" };
    }

    /// Pasta de cliente = a que tem COMPRADOR, FORMULARIOS, IMOVEL ou VENDEDOR dentro. Procura até 4 níveis abaixo.
    public static List<Cliente> Clientes(IEnumerable<string> raizes)
    {
        var l = new List<Cliente>();
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string r in raizes) if (Directory.Exists(r)) Procura(r, 4, l, vistos, Path.GetFileName(r.TrimEnd('\\', '/')));
        return l.OrderBy(c => c.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    static void Procura(string pasta, int niveis, List<Cliente> l, HashSet<string> vistos, string local)
    {
        string[] subs;
        try { subs = Directory.GetDirectories(pasta); }
        catch (Exception e) { if (e is IOException || e is UnauthorizedAccessException) return; throw; }
        if (subs.Any(s => ParteDe(s) != null && ParteDe(s) != Extratos)) 
        {
            // "local" chega com o nome do próprio cliente no fim: fica só o caminho até ele.
            if (vistos.Add(pasta)) { var c = NovoCliente(pasta); int b = local.LastIndexOf('\\'); c.Local = b < 0 ? "" : local.Substring(0, b); try { c.VeDossie(); } catch (IOException) { } catch (UnauthorizedAccessException) { } l.Add(c); }
            return;
        }
        if (niveis == 0) return;
        foreach (string s in subs)
            if (!Path.GetFileName(s).StartsWith("_") && !Path.GetFileName(s).StartsWith(".") && Path.GetFileName(s) != "node_modules")
                Procura(s, niveis - 1, l, vistos, local + "\\" + Path.GetFileName(s));
    }

    /// Pasta ou arquivo solto no programa: devolve a pasta do cliente.
    public static string PastaDoCliente(string caminho)
    {
        string c = File.Exists(caminho) ? Path.GetDirectoryName(caminho) : caminho.TrimEnd('\\', '/');
        return ParteDe(c) != null ? Path.GetDirectoryName(c) ?? c : c;
    }

    // ----- situação: "01- CONFORME", "02 - SEM ANDAMENTO", dentro da pasta do mês -----

    public const string Conforme = "CONFORME";

    /// "01- CONFORME" -> "CONFORME". null quando não é pasta de situação ("12 - DEZEMBRO" é mês).
    public static string Situacao(string pasta)
    {
        string n = Limpa(Path.GetFileName(pasta.TrimEnd(new[] { '\\', '/' }))).Trim();
        var m = Regex.Match(n, @"^\d{1,2}(\s*-\s*|\s+)(\D.*)$");
        string s = m.Success ? m.Groups[2].Value.Trim() : n;
        if (s == Conforme) return s;
        return m.Success && !Meses.Any(x => s.StartsWith(x, StringComparison.Ordinal)) ? s : null;
    }

    /// Pasta do mês: a que guarda o cliente, sem contar a da situação.
    public static string Grupo(Cliente c)
    {
        string pai = Path.GetDirectoryName(c.Pasta);
        return Situacao(pai) != null ? Path.GetDirectoryName(pai) : pai;
    }

    /// Pastas de situação que existem no mês do cliente.
    public static List<string> Situacoes(Cliente c)
    {
        return Directory.GetDirectories(Grupo(c)).Where(d => Situacao(d) != null
            && !Directory.GetDirectories(d).Any(s => ParteDe(s) != null)).OrderBy(d => d, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    /// Move a pasta do cliente para a situação (null = volta para o mês). false: a pasta da situação não existe e "criar" é false.
    public static bool Move(Cliente c, string situacao, bool criar)
    {
        try
        {
            string pai = Path.GetDirectoryName(c.Pasta), grupo = Grupo(c);
            string destino = situacao == null ? grupo : Situacoes(c).FirstOrDefault(d => Situacao(d) == situacao);
            if (destino == null)
            {
                if (!criar) return false;
                Directory.CreateDirectory(destino = Path.Combine(grupo, "01- " + situacao));
            }
            if (destino.Equals(pai, StringComparison.OrdinalIgnoreCase)) return true;
            string novo = Path.Combine(destino, Path.GetFileName(c.Pasta));
            if (Directory.Exists(novo)) throw new Falha("Já existe uma pasta com esse nome em " + Path.GetFileName(destino) + ". Nada foi movido.");
            Directory.Move(c.Pasta, novo); // mesmo disco: só troca o caminho, não copia os arquivos
            if (Situacao(pai) != null) { int b = c.Local.LastIndexOf('\\'); c.Local = b < 0 ? "" : c.Local.Substring(0, b); }
            if (situacao != null) c.Local = (c.Local == "" ? "" : c.Local + "\\") + Path.GetFileName(destino);
            c.Pasta = novo;
            return true;
        }
        catch (DirectoryNotFoundException) { throw new Falha("A pasta não está mais no lugar. Aperte F5 para atualizar a lista."); }
        catch (Exception e)
        {
            if (!(e is IOException || e is UnauthorizedAccessException)) throw;
            throw new Falha("Não consegui mover. Veja se algum documento desse cliente está aberto em algum computador.\n(" + e.Message.Trim() + ")");
        }
    }

    // ----- documentos -----

    public static List<Doc> Documentos(string cliente, bool semAntigos)
    {
        var docs = new List<Doc>();
        foreach (string dir in Directory.GetDirectories(cliente))
        {
            string parte = ParteDe(dir);
            if (parte != null)
                foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories)) 
                {
                    // EXTRATOS dentro de outra pasta (COMPRADOR\EXTRATOS) também vai para o fim.
                    bool extrato = false;
                    for (string p = Path.GetDirectoryName(f); p.Length > dir.Length; p = Path.GetDirectoryName(p)) extrato |= ParteDe(p) == Extratos;
                    docs.Add(new Doc { Caminho = f, Parte = extrato ? Extratos : parte });
                }
        }
        // Solta na pasta do cliente: só a ficha cadastro entra, junto dos formulários.
        foreach (string f in Directory.GetFiles(cliente))
            if (Regex.IsMatch(Limpa(Path.GetFileName(f)), @"^(CADASTRO|FICHA)\b")) docs.Add(new Doc { Caminho = f, Parte = "FORMULARIOS" });

        docs.RemoveAll(d => EhDossie(d.Nome) || Regex.IsMatch(Limpa(d.Nome), @"^(DESKTOP\.INI|THUMBS\.DB|~\$.*)$"));

        // "X.pdf" sai quando existe "X - assinado.pdf" na mesma parte.
        // Com "X - comprimido.pdf" na mesma pasta, vai só o comprimido.
        var assinados = new HashSet<string>(); var comprimidos = new HashSet<string>();
        foreach (var d in docs)
        {
            string limpo = Limpa(Path.GetFileNameWithoutExtension(d.Nome));
            if (EhComprimido(limpo)) comprimidos.Add(Path.GetDirectoryName(d.Caminho) + "|" + limpo);
            var m = Regex.Match(SemComprimido(limpo), "^(.*?)[ _-]+ASSINAD[AO]$");
            if (m.Success) assinados.Add(d.Parte + "|" + m.Groups[1].Value.Trim());
        }

        // Compradores: os nomes da pasta e, depois, os que aparecem nos documentos de identidade.
        var pessoas = new List<string>();
        foreach (string p in Regex.Split(Limpa(NovoCliente(cliente).Nome), @"\s+E\s+|,"))
        { var w = Palavras(p); if (w.Length > 0) pessoas.Add(w[0]); }
        foreach (var d in docs.Where(x => x.Parte == "COMPRADOR").OrderBy(x => x.Nome, StringComparer.OrdinalIgnoreCase))
        {
            var w = Palavras(Path.GetFileNameWithoutExtension(d.Nome));
            if (w.Length > 1 && Regex.IsMatch(w[0], "^(ID|RG|CNH|CPF)$") && !pessoas.Contains(w[1]) && !Regex.IsMatch(w[1], @"^(FRENTE|VERSO|\d+)$"))
                pessoas.Add(w[1]);
        }

        foreach (var d in docs)
        {
            string baseNome = Path.GetFileNameWithoutExtension(d.Nome), limpo = Limpa(d.Nome);
            var ws = Palavras(baseNome);
            int tipo = 99;
            foreach (var r in Regras[d.Parte]) if (ws.Any(w => r.R.IsMatch(w))) { tipo = r.Tipo; break; }
            int bloco = tipo, quem = 0;
            if (d.Parte == "COMPRADOR" || d.Parte == "FORMULARIOS" || d.Parte == Extratos)
            {
                quem = pessoas.FindIndex(p => ws.Contains(p));
                if (quem < 0) quem = pessoas.Count;
                if (d.Parte == "COMPRADOR" && tipo <= 2) bloco = 0; // identidade e certidão juntas, por comprador
            }
            d.Chave = string.Format("{0}{1:00}{2:00}{3:00}", Array.IndexOf(Partes, d.Parte), bloco, quem, tipo);

            if (!Aceitos.Contains(Path.GetExtension(d.Nome).ToLowerInvariant())) { d.Entra = false; d.Motivo = "não é PDF nem foto"; }
            else if (assinados.Contains(d.Parte + "|" + SemComprimido(Limpa(baseNome)).Trim())) { d.Entra = false; d.Motivo = "já tem o assinado"; }
            else if (comprimidos.Contains(Path.GetDirectoryName(d.Caminho) + "|" + Limpa(NomeComprimido(d.Caminho)))) { d.Entra = false; d.Motivo = "já tem o comprimido"; }
            else
            {
                bool velha = Regex.IsMatch(limpo, "SIMULACAO ANTERIOR|ANTERIOR.*SIMULACAO"), semAss = Regex.IsMatch(limpo, "SEM ASSINATURA|NAO ASSINAD");
                if (velha) d.Aviso = "simulação antiga";
                else if (semAss) d.Aviso = "sem assinatura";
                else if (limpo.Contains("VENCID")) d.Aviso = "vencido";
                else if (limpo.Contains("ERRAD")) d.Aviso = "documento errado";
                else if (limpo.Contains("SEM NOME")) d.Aviso = "sem nome";
                if (EhComprimido(Limpa(baseNome)))
                {
                    string de = baseNome.Substring(0, baseNome.LastIndexOf(" - ")); var ext = Regex.Match(de, @"^(.*) \((\w+)\)$");
                    string original = Path.Combine(Path.GetDirectoryName(d.Caminho), ext.Success && Convertidos.Contains("." + ext.Groups[2].Value.ToLowerInvariant()) ? ext.Groups[1].Value + "." + ext.Groups[2].Value : de + ".pdf");
                    if (File.Exists(original) && File.GetLastWriteTimeUtc(original) > File.GetLastWriteTimeUtc(d.Caminho).AddSeconds(2)) d.Aviso = "o original mudou: comprima de novo";
                }
                if (semAntigos && (velha || semAss)) { d.Entra = false; d.Motivo = d.Aviso; }
            }
        }
        OrdenaExtratos(docs.Where(d => d.Parte == Extratos).ToList(), pessoas, cliente);
        return docs.OrderBy(d => d.Chave, StringComparer.Ordinal).ThenBy(d => d.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // ----- extratos: "10 - FULANO NUBANK.pdf" -> pessoa, banco, mês -----

    static readonly string[] Meses = { "JANEIRO", "FEVEREIRO", "MARCO", "ABRIL", "MAIO", "JUNHO", "JULHO", "AGOSTO", "SETEMBRO", "OUTUBRO", "NOVEMBRO", "DEZEMBRO" };
    static readonly string[,] Bancos = {
        { "BANCO DO BRASIL|BB", "BANCO DO BRASIL" }, { "MERCADO ?PAGO", "MERCADO PAGO" }, { "NUBANK|NU BANK|NU", "NUBANK" }, { "CAIXA|CEF", "CAIXA" },
        { "PAGBANK|PAGSEGURO", "PAGBANK" }, { "C6|C6 ?BANK", "C6" }, { "INTER", "INTER" }, { "ITAU", "ITAU" }, { "BRADESCO", "BRADESCO" }, { "SANTANDER", "SANTANDER" },
        { "PIC ?PAY", "PICPAY" }, { "SICOOB", "SICOOB" }, { "SICREDI", "SICREDI" }, { "NEON", "NEON" }, { "NEXT", "NEXT" }, { "WILL", "WILL" }, { "BANCO PAN|PAN", "PAN" },
        { "BANCO ORIGINAL|ORIGINAL", "ORIGINAL" }, { "SAFRA", "SAFRA" }, { "BRB", "BRB" }, { "STONE", "STONE" }, { "CORA", "CORA" }, { "INFINITE ?PAY", "INFINITEPAY" }, { "BMG", "BMG" } };

    static void OrdenaExtratos(List<Doc> docs, List<string> pessoas, string cliente)
    {
        var doCliente = Palavras(NovoCliente(cliente).Nome);
        var lidos = docs.Select(d =>
        {
            var ws = Palavras(Path.GetFileNameWithoutExtension(d.Nome)).ToList();
            int ano = 0, mes = 0;
            int i = ws.FindIndex(w => Regex.IsMatch(w, @"^20\d\d$"));
            if (i >= 0) { ano = int.Parse(ws[i]); ws.RemoveAt(i); }
            i = ws.FindIndex(w => Regex.IsMatch(w, "^(0?[1-9]|1[0-2])$"));
            if (i >= 0) mes = int.Parse(ws[i]);
            else
            {
                // Mês por extenso ou abreviado; "MARCO" que é nome de comprador não conta.
                i = ws.FindIndex(w => w.Length >= 3 && !pessoas.Contains(w) && !doCliente.Contains(w) && Meses.Any(m => m == w || m.Substring(0, 3) == w));
                if (i >= 0) mes = Array.FindIndex(Meses, m => m.StartsWith(ws[i], StringComparison.Ordinal)) + 1;
            }
            if (i >= 0) ws.RemoveAt(i);
            int quem = pessoas.FindIndex(p => ws.Contains(p));
            string texto = string.Join(" ", ws), banco = null;
            for (int b = 0; b < Bancos.GetLength(0) && banco == null; b++)
            {
                var m = Regex.Match(texto, @"\b(" + Bancos[b, 0] + @")\b");
                if (m.Success) { banco = Bancos[b, 1]; texto = texto.Remove(m.Index, m.Length); }
            }
            // O que sobra: nome de quem não está na pasta, ou um banco fora da lista.
            string resto = string.Join(" ", Palavras(texto).Where(w => !pessoas.Contains(w) && !doCliente.Contains(w)
                && !Regex.IsMatch(w, @"^(EXTRATOS?|BANCARIO|BANCO|CONTA|CORRENTE|COMPRIMIDO|JPE?G|PNG|DE|DO|DA|E|\d+)$")));
            return new { d, ano, mes, quem, pessoa = quem < 0 ? resto : "", banco = banco ?? (quem < 0 ? "" : resto) };
        }).ToList();

        // Sem ano no nome, 11, 12, 01 é virada de ano: a sequência começa depois do maior intervalo sem extrato.
        var usados = lidos.Where(x => x.mes > 0 && x.ano == 0).Select(x => x.mes).Distinct().OrderBy(m => m).ToList();
        int inicio = 1, maior = usados.Count == 0 ? 0 : usados[0] + 12 - usados[usados.Count - 1];
        for (int i = 1; i < usados.Count; i++) if (usados[i] - usados[i - 1] > maior) { maior = usados[i] - usados[i - 1]; inicio = usados[i]; }

        foreach (var x in lidos)
        {
            int ordem = x.mes == 0 ? 999999 : x.ano > 0 ? x.ano * 12 + x.mes : (x.mes - inicio + 12) % 12;
            x.d.Chave = Array.IndexOf(Partes, Extratos) + (x.quem < 0 ? pessoas.Count : x.quem).ToString("00") + "\u0001" + x.pessoa + "\u0001" + x.banco + "\u0001" + ordem.ToString("000000");
            if (x.mes == 0 && x.d.Aviso == null && x.d.Motivo == null) x.d.Aviso = "sem o mês no nome";
        }
    }

    // ----- Filee -----

    static List<string> Filee()
    {
        string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        return new[] {
            Environment.GetEnvironmentVariable("FILEE_CLI"),
            Path.Combine(Environment.GetEnvironmentVariable("ProgramW6432") ?? "", @"Filee\filee-cli.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Filee\filee-cli.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Filee\filee-cli.exe"),
            Path.Combine(docs, @"PROJETOS\Filee\publish\win-x64\filee-cli.exe") }
            .Where(p => !string.IsNullOrEmpty(p) && File.Exists(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// Deixa a janela interromper a compressão. O original e o que já ficou pronto não mudam.
    public class Cancela
    {
        Process p; bool pedido;
        public bool Pedido { get { lock (this) return pedido; } }
        public void Pede() { lock (this) { pedido = true; Mata(); } }
        public void Confere() { if (Pedido) throw new OperationCanceledException(); }
        internal void Roda(Process novo) { lock (this) { p = novo; if (pedido) Mata(); } }
        void Mata() { if (p != null) try { p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } } // já terminou
    }

    static int Roda(string exe, string preset, string saida, IEnumerable<string> arquivos, out bool ok, Cancela cancela = null, bool para = true)
    {
        var a = new StringBuilder("convert");
        foreach (string f in arquivos) a.Append(" \"").Append(f).Append('"');
        a.Append(" --preset ").Append(preset).Append(" -o \"").Append(saida).Append("\" --json");
        var info = new ProcessStartInfo(exe, a.ToString())
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 };
        using (var p = Process.Start(info))
        {
            if (cancela != null && para) cancela.Roda(p);
            p.ErrorDataReceived += delegate { };
            p.BeginErrorReadLine();
            string texto = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            ok = false;
            if (cancela != null) { cancela.Roda(null); cancela.Confere(); }
            if (p.ExitCode != 2 && texto.Trim() != "")
            {
                var r = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(texto.Trim('\uFEFF', ' ', '\r', '\n'));
                ok = ((object[])r["files"]).Cast<Dictionary<string, object>>().All(f => (string)f["state"] == "done");
            }
            return p.ExitCode;
        }
    }

    /// Junta os documentos na ordem dada e salva como "NOME - DOSSIE.pdf". Lança Falha com a mensagem para a tela.
    public static string Junta(Cliente c, List<Doc> docs, Action<string> andamento)
    {
        var arquivos = docs.Where(d => d.Entra).Select(d => d.Caminho).ToList();
        if (arquivos.Count == 0) throw new Falha("Não há documentos para juntar.");
        if (arquivos.Count == 1) throw new Falha("Só há um documento marcado. São precisos pelo menos dois.");
        var exes = Filee();
        if (exes.Count == 0) throw new Falha("Não encontrei o Filee instalado neste computador.");
        string tmp = Path.Combine(Path.GetTempPath(), "dossie-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            foreach (string exe in exes)
                foreach (string preset in new[] { "merge-dossier", "merge-pdf" })
                {
                    bool ok;
                    andamento("Juntando " + arquivos.Count + " documentos...");
                    if (Roda(exe, preset, tmp, arquivos, out ok) == 2) continue; // este Filee não tem esse botão
                    string pdf = Directory.GetFiles(tmp, "*.pdf").FirstOrDefault();
                    if (!ok || pdf == null) throw new Falha(Culpados(exe, preset, tmp, arquivos, andamento));
                    // Copia inteiro com outro nome e só então troca: se a rede cair no meio, o dossiê antigo continua lá.
                    string novo = Path.Combine(c.Pasta, "~dossie-novo.tmp");
                    try
                    {
                        andamento("Salvando...");
                        File.Copy(pdf, novo, true);
                        if (File.Exists(c.Dossie)) File.Delete(c.Dossie);
                        File.Move(novo, c.Dossie);
                        File.Delete(Path.Combine(c.Pasta, c.Nome + " - DOSSIE - comprimido.pdf")); // era do dossiê anterior
                    }
                    catch (Exception e)
                    {
                        if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                        try { File.Delete(novo); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                        throw new Falha("Não consegui salvar na pasta do cliente. Veja se o dossiê está aberto em algum computador, ou se você pode gravar nessa pasta da rede.\n(" + e.Message + ")");
                    }
                    return c.Dossie;
                }
            throw new Falha("O Filee não respondeu. Abra o Filee uma vez e tente de novo.");
        }
        finally { try { Directory.Delete(tmp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    // ----- comprimir -----

    /// O que vira PDF antes de comprimir. Word, Excel e PowerPoint dependem do Office (ou LibreOffice) do computador.
    public static readonly string[] Convertidos = { ".jpg", ".jpeg", ".png", ".heic", ".heif", ".webp", ".tif", ".tiff", ".bmp",
        ".doc", ".docx", ".odt", ".rtf", ".txt", ".xls", ".xlsx", ".ods", ".ppt", ".pptx" };
    // Ao cancelar um destes, espera a conversão acabar: parar no meio deixaria o Word ou o Excel aberto escondido.
    static readonly string[] DoOffice = { ".doc", ".docx", ".odt", ".rtf", ".txt", ".xls", ".xlsx", ".ods", ".ppt", ".pptx" };
    public static bool DaParaComprimir(string arquivo)
    {
        string e = Path.GetExtension(arquivo).ToLowerInvariant();
        return (e == ".pdf" || Convertidos.Contains(e)) && !EhComprimido(Limpa(Path.GetFileNameWithoutExtension(arquivo)));
    }

    // "CNH.pdf" -> "CNH - comprimido"; "CNH.jpg" -> "CNH (jpg) - comprimido", para não confundir com o de um PDF de mesmo nome.
    static string NomeComprimido(string arquivo)
    {
        string e = Path.GetExtension(arquivo).TrimStart(new[] { '.' }).ToLowerInvariant();
        return Path.GetFileNameWithoutExtension(arquivo) + (e == "pdf" ? "" : " (" + e + ")") + " - comprimido";
    }
    static bool EhComprimido(string limpo) { return limpo.EndsWith(" - COMPRIMIDO", StringComparison.Ordinal); }
    static string SemComprimido(string limpo) { return Regex.Replace(limpo, @"( \((JPE?G|PNG|HEI[CF]|WEBP|TIFF?|BMP|DOCX?|ODT|RTF|TXT|XLSX?|ODS|PPTX?)\))? - COMPRIMIDO$", ""); }

    public class Comprimido
    {
        public string Novo; public long Antes, Depois; // Novo null: já estava no menor tamanho
        static string MB(long b) { return (b / 1048576.0).ToString(b < 104858 ? "0.00" : "0.0") + " MB"; }
        public string Texto { get { return Novo == null ? "já está no menor tamanho (" + MB(Antes) + ")" : (Convertido ? "virou PDF, " : "") + MB(Antes) + " -> " + MB(Depois); } }
        public bool Convertido;
    }

    /// Cria o PDF comprimido ao lado do original, que não muda. O que não é PDF vira PDF antes.
    public static Comprimido Comprime(string arquivo, Cancela cancela = null)
    {
        bool ehPdf = Path.GetExtension(arquivo).Equals(".pdf", StringComparison.OrdinalIgnoreCase);
        if (EhComprimido(Limpa(Path.GetFileNameWithoutExtension(arquivo)))) throw new Falha("Este já é o comprimido.");
        if (!DaParaComprimir(arquivo)) throw new Falha("Não sei transformar esse tipo de arquivo em PDF.");
        var exes = Filee();
        if (exes.Count == 0) throw new Falha("Não encontrei o Filee instalado neste computador.");
        string tmp = Path.Combine(Path.GetTempPath(), "dossie-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        try
        {
            foreach (string exe in exes)
            {
                bool ok; string pdf = arquivo;
                if (!ehPdf)
                {
                    string meio = Path.Combine(tmp, "pdf"); Directory.CreateDirectory(meio);
                    if (Roda(exe, "to-pdf", meio, new[] { arquivo }, out ok, cancela, !DoOffice.Contains(Path.GetExtension(arquivo).ToLowerInvariant())) == 2) continue;
                    pdf = Directory.GetFiles(meio, "*.pdf").FirstOrDefault();
                    if (!ok || pdf == null) throw new Falha("Não consegui transformar em PDF. O arquivo pode estar corrompido, aberto ou com senha, ou falta o Word/Excel neste computador.");
                }
                if (Roda(exe, "compress-pdf", tmp, new[] { pdf }, out ok, cancela) == 2) continue; // este Filee não comprime
                string feito = Directory.GetFiles(tmp, "*.pdf").FirstOrDefault();
                if (!ok || feito == null) throw new Falha("Não consegui comprimir. O arquivo está corrompido ou com senha.");
                var r = new Comprimido { Antes = new FileInfo(arquivo).Length, Depois = new FileInfo(feito).Length, Convertido = !ehPdf };
                if (ehPdf && r.Depois > r.Antes * 0.95) return r; // ganho pequeno não vale outro arquivo na pasta
                string pasta = Path.GetDirectoryName(arquivo), parcial = Path.Combine(pasta, "~comprimido-" + Guid.NewGuid().ToString("N") + ".tmp");
                r.Novo = Path.Combine(pasta, NomeComprimido(arquivo) + ".pdf");
                try { File.Copy(feito, parcial); if (File.Exists(r.Novo)) File.Delete(r.Novo); File.Move(parcial, r.Novo); }
                catch (Exception e)
                {
                    if (!(e is IOException || e is UnauthorizedAccessException)) throw;
                    try { File.Delete(parcial); } catch (IOException) { } catch (UnauthorizedAccessException) { }
                    throw new Falha("Não consegui salvar. Veja se o comprimido está aberto, ou se você pode gravar nessa pasta. (" + e.Message.Trim() + ")");
                }
                return r;
            }
            throw new Falha("O Filee deste computador não tem a opção de comprimir. Atualize o Filee.");
        }
        finally { try { Directory.Delete(tmp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    // O Filee não diz qual arquivo travou: testa um por um com um PDF que sabemos que abre.
    static string Culpados(string exe, string preset, string tmp, List<string> arquivos, Action<string> andamento)
    {
        string bom = Path.Combine(tmp, "teste.pdf");
        File.WriteAllText(bom, PdfVazio(), Encoding.ASCII);
        var ruins = new List<string>();
        for (int i = 0; i < arquivos.Count; i++)
        {
            andamento("Um arquivo não abriu. Procurando qual... " + (i + 1) + " de " + arquivos.Count);
            bool ok;
            Roda(exe, preset, Path.Combine(tmp, "t"), new[] { bom, arquivos[i] }, out ok);
            if (!ok) ruins.Add(arquivos[i]);
        }
        return ruins.Count == 0 ? "O Filee não conseguiu juntar os documentos. Tente de novo."
            : "Não gerou. Estes arquivos estão corrompidos ou com senha:\n\n" + string.Join("\n", ruins.Select(r => Path.GetFileName(Path.GetDirectoryName(r)) + "\\" + Path.GetFileName(r)));
    }
    static string PdfVazio()
    {
        string[] o = { "<</Type/Catalog/Pages 2 0 R>>", "<</Type/Pages/Kids[3 0 R]/Count 1>>", "<</Type/Page/Parent 2 0 R/MediaBox[0 0 99 99]>>" };
        var b = new StringBuilder("%PDF-1.4\n"); string x = "";
        for (int i = 0; i < 3; i++) { x += b.Length.ToString("0000000000") + " 00000 n \n"; b.Append(i + 1).Append(" 0 obj\n").Append(o[i]).Append("\nendobj\n"); }
        int pos = b.Length;
        return b.Append("xref\n0 4\n0000000000 65535 f \n").Append(x).Append("trailer\n<</Size 4/Root 1 0 R>>\nstartxref\n").Append(pos).Append("\n%%EOF\n").ToString();
    }
}
