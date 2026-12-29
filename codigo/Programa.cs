using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Dossiê Pronto")]
[assembly: AssemblyProduct("Dossiê Pronto")]
[assembly: AssemblyVersion(Programa.Versao + ".0")]

static class Config
{
    static string Pasta { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "JuntarDossie"); } }
    static string Le(string n) { string f = Path.Combine(Pasta, n); return File.Exists(f) ? File.ReadAllText(f, Encoding.UTF8) : null; }
    static void Grava(string n, string t) { Directory.CreateDirectory(Pasta); File.WriteAllText(Path.Combine(Pasta, n), t, Encoding.UTF8); }

    public static List<string> Pastas
    {
        get
        {
            string t = Le("pastas.txt");
            return t != null ? t.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList()
                : new List<string> { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "FECHAMENTO") };
        }
        set { Grava("pastas.txt", string.Join("\r\n", value)); }
    }
    public static void Erro(string t) { Grava("erro.txt", DateTime.Now + "\r\n" + t); }
    public static bool SemAntigos { get { return Le("semantigos.txt") == "1"; } set { Grava("semantigos.txt", value ? "1" : "0"); } }
}

static class Programa
{
    public const string Versao = "1.7.0"; // muda a cada publicação
    const string Nome = "Dossiê Pronto", Chave = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DossiePronto";
    // Botão direito do Windows, para cada tipo de arquivo que dá para comprimir.
    static string Menu(string extensao) { return @"Software\Classes\SystemFileAssociations\" + extensao + @"\shell\DossieProntoComprimir"; }
    static string Destino { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "DossiePronto", "Dossie Pronto.exe"); } }
    static string[] Atalhos
    {
        get
        {
            return new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs }
                .Select(p => Path.Combine(Environment.GetFolderPath(p), Nome + ".lnk")).ToArray();
        }
    }
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        try { SetProcessDPIAware(); } catch (Exception) { }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        if (args.Contains("--atualizar")) { Instala(true); return; }
        if (args.Contains("--comprimir")) { Comprime.Abre(args.Where(a => a != "--comprimir").ToArray()); return; }
        if (args.Contains("--desinstalar")) { Desinstala(); return; }
        if (!args.Contains("--sem-instalar") && !Application.ExecutablePath.Equals(Destino, StringComparison.OrdinalIgnoreCase)) { Instala(false); return; }
        // Erro inesperado: mostra a mensagem e guarda o detalhe, em vez de fechar o programa.
        Application.ThreadException += (s, e) =>
        {
            try { Config.Erro(e.Exception.ToString()); } catch (Exception) { }
            MessageBox.Show("Aconteceu um erro. Mande um print desta mensagem.\n\n" + e.Exception.GetType().Name + ": " + e.Exception.Message, "Dossiê Pronto " + Versao, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        };
        Application.Run(new Tela(args.Where(a => !a.StartsWith("--")).ToArray(), args.Contains("--atualizado")));
    }

    static void Instala(bool atualizando)
    {
        if (!atualizando && MessageBox.Show("Instalar o Dossiê Pronto neste computador?\n\nEle cria um atalho na Área de Trabalho e no menu Iniciar.", "Instalar Dossiê Pronto",
            MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        try
        {
            if (!FechaAbertos()) return;
            Directory.CreateDirectory(Path.GetDirectoryName(Destino));
            for (int t = 0; ; t++) // na atualização, o programa antigo ainda pode estar fechando
                try { File.Copy(Application.ExecutablePath, Destino, true); break; }
                catch (IOException) { if (!atualizando || t >= 40) throw; System.Threading.Thread.Sleep(250); }
            foreach (string a in Atalhos) Atalho(a);
            using (var k = Registry.CurrentUser.CreateSubKey(Chave))
            {
                k.SetValue("DisplayName", "Dossiê Pronto"); k.SetValue("DisplayVersion", Versao);
                k.SetValue("DisplayIcon", Destino); k.SetValue("UninstallString", "\"" + Destino + "\" --desinstalar");
                k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
            }
            foreach (string x in new[] { ".pdf" }.Concat(Motor.Convertidos)) using (var k = Registry.CurrentUser.CreateSubKey(Menu(x)))
            {
                k.SetValue("MUIVerb", x == ".pdf" ? "Comprimir PDF" : "Transformar em PDF comprimido"); k.SetValue("Icon", "\"" + Destino + "\",0");
                using (var c = k.CreateSubKey("command")) c.SetValue("", "\"" + Destino + "\" --comprimir \"%1\"");
            }
            TiraNomeAntigo();
            Process.Start(Destino, atualizando ? "--atualizado" : "");
        }
        catch (Exception e)
        {
            MessageBox.Show("Não consegui instalar. Se o Dossiê Pronto estiver aberto, feche e tente de novo.\n\n" + e.Message, "Instalar Dossiê Pronto", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // Fecha as janelas abertas do programa instalado, senão o Windows não deixa trocar o arquivo. false: a pessoa preferiu não fechar.
    static bool FechaAbertos()
    {
        var abertos = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Destino)).Where(p =>
        {
            try { return p.Id != Process.GetCurrentProcess().Id && p.MainModule.FileName.Equals(Destino, StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; } // já fechou, ou é de outro usuário
        }).ToList();
        foreach (var p in abertos) try { p.CloseMainWindow(); } catch (InvalidOperationException) { }
        var limite = DateTime.Now.AddSeconds(8);
        foreach (var p in abertos) p.WaitForExit(Math.Max(0, (int)(limite - DateTime.Now).TotalMilliseconds));
        abertos.RemoveAll(p => p.HasExited);
        if (abertos.Count == 0) return true;
        // Não fechou sozinho: está juntando um dossiê ou com outra janela aberta. Só força se a pessoa confirmar.
        if (MessageBox.Show("O Dossiê Pronto ainda está aberto e pode estar juntando um dossiê.\n\nSe estiver, espere terminar antes de clicar em OK.\n\nFechar o programa e continuar?", "Instalar Dossiê Pronto",
            MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return false;
        foreach (var p in abertos) { try { p.Kill(); } catch (InvalidOperationException) { } p.WaitForExit(5000); }
        return true;
    }

    // A primeira versão se chamava Juntar Dossie: tira os atalhos e o programa dela. As configurações continuam valendo.
    static void TiraNomeAntigo()
    {
        try
        {
            foreach (string a in Atalhos) File.Delete(Path.Combine(Path.GetDirectoryName(a), "Juntar Dossie.lnk"));
            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\JuntarDossie", false);
            string velho = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "JuntarDossie");
            if (File.Exists(Path.Combine(velho, "Juntar Dossie.exe"))) { File.Delete(Path.Combine(velho, "Juntar Dossie.exe")); Directory.Delete(velho); }
        }
        catch (IOException) { } catch (UnauthorizedAccessException) { } // aberto: fica o arquivo, sem atalho
    }

    static void Atalho(string caminho)
    {
        var tipo = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(tipo);
        object lnk = tipo.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { caminho });
        Action<string, object> poe = (n, v) => lnk.GetType().InvokeMember(n, BindingFlags.SetProperty, null, lnk, new[] { v });
        poe("TargetPath", Destino); poe("WorkingDirectory", Path.GetDirectoryName(Destino)); poe("IconLocation", Destino + ",0");
        lnk.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
    }

    static void Desinstala()
    {
        if (MessageBox.Show("Remover o Dossiê Pronto?\n\nOs dossiês e documentos dos clientes não são apagados.", "Dossiê Pronto", MessageBoxButtons.OKCancel, MessageBoxIcon.Question) != DialogResult.OK) return;
        foreach (string a in Atalhos) if (File.Exists(a)) File.Delete(a);
        Registry.CurrentUser.DeleteSubKeyTree(Chave, false); 
        foreach (string x in new[] { ".pdf" }.Concat(Motor.Convertidos)) Registry.CurrentUser.DeleteSubKeyTree(Menu(x), false);
        // O programa não apaga a si mesmo aberto: o cmd espera ele fechar e apaga só este arquivo e a pasta vazia.
        Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Destino + "\" & rd \"" + Path.GetDirectoryName(Destino) + "\"")
        { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
    }
}
