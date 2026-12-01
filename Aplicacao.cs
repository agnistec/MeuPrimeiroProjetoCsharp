using System;
using System.IO;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using SolidWorks.Interop.swdocumentmgr;

namespace MeuPrimeiroProjeto;

// Único ponto de entrada; Program.cs continua preservado e excluído da compilação.
internal static class Aplicacao
{
    // false: lê todas as montagens e peças da pasta informada.
    // true: lê somente a peça informada em CaminhoPeca.
    private static bool LerPecaIndividual = false;

    // CaminhoPeca só é usado no modo individual. O prefixo @ permite barras invertidas.
    private static string CaminhoPeca = @"C:\Users\agnisstocco\Documents\Teste_API.SLDPRT";
    private static string CaminhoPasta = @"C:\Users\agnisstocco\Documents\Teste_Api";

    // Retorna 0 em caso de sucesso e 1 em caso de falha para o terminal.
    private static int Main()
    {
        Console.WriteLine("Leitura de dados pelo SolidWorks Document Manager");

        try
        {
            SwDMApplication aplicacao = LicencaDocumentManager.CriarAplicacao();

            Console.WriteLine("Conexão com o SolidWorks Document Manager criada com sucesso!");
            if (LerPecaIndividual)
            {
                Console.WriteLine("\n=== DADOS DA PEÇA ===");
                return LerArquivo(aplicacao, CaminhoPeca, ".SLDPRT", LeituraDados_Peça.LerPeca);
            }

            return LeituraPasta.Ler(aplicacao, CaminhoPasta);
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine(ex.Message);
            return 1;
        }
        catch (COMException ex)
        {
            // Exibe apenas o código da falha, sem expor a chave de licença.
            Console.WriteLine($"Falha na operação com o Document Manager (código 0x{ex.HResult:X8}).");
            Console.WriteLine("Confira a chave, a instalação do Document Manager e o arquivo informado.");
            return 1;
        }
        catch (IOException)
        {
            Console.WriteLine("Falha de leitura. Verifique o arquivo .env e a pasta informada.");
            return 1;
        }
        catch (UnauthorizedAccessException)
        {
            Console.WriteLine("Sem permissão de leitura. Verifique o arquivo .env e a pasta informada.");
            return 1;
        }
    }

    // Valida cada caminho separadamente, sem impedir a leitura do outro arquivo.
    internal static int LerArquivo(SwDMApplication aplicacao, string caminho,
        string extensaoEsperada, Func<SwDMApplication, string, int> leitor)
    {
        if (!Path.GetExtension(caminho).Equals(extensaoEsperada, StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine($"O caminho deve apontar para um arquivo {extensaoEsperada}: {caminho}");
            return 1;
        }

        if (!File.Exists(caminho))
        {
            Console.WriteLine($"Arquivo não encontrado: {caminho}");
            return 1;
        }

        try
        {
            return leitor(aplicacao, caminho);
        }
        catch (COMException ex)
        {
            Console.WriteLine($"Falha ao ler {Path.GetFileName(caminho)} (código 0x{ex.HResult:X8}).");
            return 1;
        }
    }
}
