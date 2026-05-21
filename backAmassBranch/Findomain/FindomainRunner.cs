using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;

namespace FindomainRunner
{
    /// <summary>
    /// Aplicación ejecutable para probar Findomain fácilmente
    /// Uso: FindomainRunner.exe [domain] [timeout]
    /// </summary>
    class Program
    {
        private const string ProjectPath = @"C:\Users\serhii.synyshyn\RiderProjects\backAmassBranch\Findomain";
        
        static async Task Main(string[] args)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            
            ShowBanner();
            
            if (args.Length == 0 || args[0] == "--help" || args[0] == "-h")
            {
                ShowHelp();
                return;
            }
            
            try
            {
                // Validar que existe el proyecto
                if (!Directory.Exists(ProjectPath))
                {
                    Console.WriteLine("❌ Error: No se encontró el directorio del proyecto");
                    Console.WriteLine($"   Esperado: {ProjectPath}");
                    return;
                }
                
                string domain = args.Length > 0 ? args[0] : "google.com";
                int timeout = args.Length > 1 && int.TryParse(args[1], out int t) ? t : 60;
                
                await ExecuteTest(domain, timeout);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error: {ex.Message}");
            }
        }
        
        static void ShowBanner()
        {
            Console.ForegroundColor = ConsoleColor.Cyan;
            Console.WriteLine("╔════════════════════════════════════════════════╗");
            Console.WriteLine("║     Findomain Test Runner - Versión 1.0        ║");
            Console.WriteLine("╚════════════════════════════════════════════════╝");
            Console.ResetColor();
            Console.WriteLine();
        }
        
        static void ShowHelp()
        {
            Console.ForegroundColor = ConsoleColor.Yellow;
            Console.WriteLine("GUÍA DE USO:");
            Console.ResetColor();
            Console.WriteLine();
            Console.WriteLine("Ejecutar consola interactiva:");
            Console.WriteLine("  FindomainRunner.exe");
            Console.WriteLine();
            Console.WriteLine("Probar un dominio:");
            Console.WriteLine("  FindomainRunner.exe google.com");
            Console.WriteLine();
            Console.WriteLine("Probar con timeout personalizado:");
            Console.WriteLine("  FindomainRunner.exe github.com 120");
            Console.WriteLine();
            Console.WriteLine("Levantar servidor API:");
            Console.WriteLine("  FindomainRunner.exe --server");
            Console.WriteLine();
            Console.WriteLine("Pruebas rápidas:");
            Console.WriteLine("  FindomainRunner.exe --quick");
            Console.WriteLine();
        }
        
        static async Task ExecuteTest(string domain, int timeout)
        {
            Console.ForegroundColor = ConsoleColor.Green;
            Console.WriteLine($"🚀 Iniciando prueba para: {domain}");
            Console.ResetColor();
            Console.WriteLine($"⏱️  Timeout: {timeout} segundos");
            Console.WriteLine();
            
            try
            {
                // Verificar que findomain está disponible
                if (!IsFinddomainInstalled())
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("❌ Error: findomain no está instalado");
                    Console.ResetColor();
                    Console.WriteLine();
                    Console.WriteLine("Solución: Instala findomain desde https://github.com/Findomain/Findomain");
                    return;
                }
                
                // Cambiar al directorio del proyecto
                Directory.SetCurrentDirectory(ProjectPath);
                
                // Ejecutar la consola de pruebas
                var psi = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = "run --configuration Debug -- --test-console",
                    UseShellExecute = false,
                    RedirectStandardInput = false,
                    CreateNoWindow = false
                };
                
                using (var process = Process.Start(psi))
                {
                    if (process != null)
                    {
                        process.WaitForExit();
                    }
                }
            }
            catch (Exception ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"❌ Error: {ex.Message}");
                Console.ResetColor();
            }
        }
        
        static bool IsFinddomainInstalled()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "findomain",
                    Arguments = "--version",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                
                using (var process = Process.Start(psi))
                {
                    if (process != null)
                    {
                        process.WaitForExit(5000);
                        return process.ExitCode == 0;
                    }
                }
                
                return false;
            }
            catch
            {
                return false;
            }
        }
    }
}

