// Comprimir PDF no botão direito do Windows.
// Clássico: chaves por tipo de arquivo, sem administrador. No Windows 11 ficam em "Mostrar mais opções".
// Windows 11: DossieProntoMenu.dll + .msix (pasta menu), no primeiro menu. O Windows pede administrador uma vez por computador.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

static class MenuWindows
{
    const string Dll = "DossieProntoMenu.dll", Pacote = "DossieProntoMenu.msix", NomePacote = "DossiePronto.Menu";
    const string Familia = "DossiePronto.Menu_kav4x897pnvtw"; // nome + código que o Windows calcula do Publisher do AppxManifest.xml
    static string Pasta { get { return Path.GetDirectoryName(Programa.Destino); } }
    static string Chave(string extensao) { return @"Software\Classes\SystemFileAssociations\" + extensao + @"\shell\DossieProntoComprimir"; }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern int GetPackagesByPackageFamily(string familia, ref uint quantos, IntPtr nomes, ref uint tamanho, IntPtr texto);

    /// O primeiro menu do Windows 11 já tem a opção.
    public static bool Ativo
    {
        get
        {
            try { uint n = 0, t = 0; int r = GetPackagesByPackageFamily(Familia, ref n, IntPtr.Zero, ref t, IntPtr.Zero); return (r == 0 || r == 122) && n > 0; }
            catch (EntryPointNotFoundException) { return false; }
        }
    }

    /// Dá para ativar: Windows 11 de 64 bits, programa instalado e ainda sem a opção.
    public static bool PodeAtivar
    {
        get
        {
            int versao; // Environment.OSVersion não diz a verdade para programa sem manifesto
            using (var k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                if (k == null || !int.TryParse(k.GetValue("CurrentBuildNumber") as string, out versao) || versao < 22000) return false;
            return Environment.Is64BitOperatingSystem && File.Exists(Path.Combine(Pasta, Dll)) && File.Exists(Path.Combine(Pasta, Pacote)) && !Ativo;
        }
    }

    /// Na instalação: deixa os arquivos ao lado do programa e as chaves do menu clássico.
    public static void Instala()
    {
        foreach (string velho in Directory.GetFiles(Pasta, Dll + ".*.old")) try { File.Delete(velho); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        foreach (string nome in new[] { Dll, Pacote })
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(nome))
            {
                var novo = new byte[s.Length]; int lido = 0;
                while (lido < novo.Length) lido += s.Read(novo, lido, novo.Length - lido);
                string f = Path.Combine(Pasta, nome);
                if (File.Exists(f))
                {
                    if (File.ReadAllBytes(f).SequenceEqual(novo)) continue;
                    File.Move(f, f + "." + Guid.NewGuid().ToString("N") + ".old"); // em uso, o Windows deixa renomear, mas não trocar
                }
                File.WriteAllBytes(f, novo);
            }
        Classico(!Ativo);
    }

    // Com a opção no primeiro menu, a clássica sai, para não aparecer duas vezes em "Mostrar mais opções".
    static void Classico(bool liga)
    {
        foreach (string x in new[] { ".pdf" }.Concat(Motor.Convertidos))
            if (!liga) Registry.CurrentUser.DeleteSubKeyTree(Chave(x), false);
            else using (var k = Registry.CurrentUser.CreateSubKey(Chave(x)))
            {
                k.SetValue("MUIVerb", x == ".pdf" ? "Comprimir PDF" : "Transformar em PDF comprimido"); k.SetValue("Icon", "\"" + Programa.Destino + "\",0");
                using (var c = k.CreateSubKey("command")) c.SetValue("", "\"" + Programa.Destino + "\" --comprimir \"%1\"");
            }
    }

    /// Registra no primeiro menu. Lança Falha com o motivo; false se a pessoa não autorizou.
    public static bool Ativa()
    {
        string erro = Path.Combine(Path.GetTempPath(), "dossie-pronto-menu-" + Guid.NewGuid().ToString("N") + ".txt");
        try
        {
            string motivo = "";
            using (var p = Process.Start(PowerShell("Add-AppxPackage -Path " + Aspas(Path.Combine(Pasta, Pacote)) + " -ExternalLocation " + Aspas(Pasta) + " -AllowUnsigned -ForceUpdateFromAnyVersion", erro, true)))
            {
                if (!p.WaitForExit(180000)) throw new Falha("O Windows demorou demais para responder.");
                if (p.ExitCode != 0) motivo = File.Exists(erro) ? File.ReadAllText(erro) : "código " + p.ExitCode;
            }
            if (motivo != "") throw new Falha("O Windows não aceitou.\n\n" + motivo.Split(new[] { "NOTE:", "OBSERVAÇÃO:", "OBSERVA" }, StringSplitOptions.None)[0].Trim());
            if (!Ativo) throw new Falha("O Windows aceitou, mas não para este usuário. Isso acontece quando a autorização é dada com a conta de outra pessoa.");
            Classico(false);
            return true;
        }
        catch (Win32Exception e) { if (e.NativeErrorCode == 1223) return false; throw new Falha(e.Message); }
        finally { try { File.Delete(erro); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }

    public static void Remove()
    {
        Classico(false);
        if (Ativo) try { using (var p = Process.Start(PowerShell("Get-AppxPackage -Name " + Aspas(NomePacote) + " | Remove-AppxPackage", Path.Combine(Path.GetTempPath(), "dossie-pronto-menu.txt"), false))) p.WaitForExit(60000); }
            catch (Win32Exception) { }
    }

    static string Aspas(string t) { return "'" + System.Text.RegularExpressions.Regex.Replace(t, "['\u2018\u2019\u201A\u201B]", "$0$0") + "'"; }
    static ProcessStartInfo PowerShell(string comando, string erro, bool administrador)
    {
        var i = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
            "-NoLogo -NoProfile -NonInteractive -Command \"$ErrorActionPreference = 'Stop'; try { " + comando + "; exit 0 } catch { [IO.File]::WriteAllText(" + Aspas(erro) + ", $_.Exception.Message); exit 1 }\"");
        if (administrador) { i.UseShellExecute = true; i.Verb = "runas"; i.WindowStyle = ProcessWindowStyle.Hidden; }
        else { i.UseShellExecute = false; i.CreateNoWindow = true; }
        return i;
    }
}
