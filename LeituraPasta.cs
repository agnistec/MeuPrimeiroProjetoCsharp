using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SolidWorks.Interop.swdocumentmgr;

namespace MeuPrimeiroProjeto;

// Organiza a extração em lote, reutilizando os leitores de documentos e da hierarquia.
internal static class LeituraPasta
{
    public static int Ler(SwDMApplication aplicacao, string pasta)
    {
        if (!Directory.Exists(pasta))
        {
            Console.WriteLine($"Pasta não encontrada: {pasta}");
            return 1;
        }

        var montagens = new List<string>();
        var pecas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool completo = BuscarArquivos(Path.GetFullPath(pasta), montagens, pecas);
        montagens.Sort(StringComparer.OrdinalIgnoreCase);
        Console.WriteLine($"Pasta: {pasta}");
        Console.WriteLine($"Encontrados: {montagens.Count} montagem(ns) e {pecas.Count} peça(s) na pasta e subpastas.");

        // A mesma peça pode pertencer a várias montagens. Ela aparece no bloco de
        // cada montagem, mas não será repetida na lista final de peças avulsas.
        var pecasReferenciadas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int indice = 0; indice < montagens.Count; indice++)
        {
            string montagem = montagens[indice];
            Console.WriteLine($"\n=== MONTAGEM {indice + 1} DE {montagens.Count} ===");
            Console.WriteLine(montagem);
            Console.WriteLine("\n=== DADOS DA MONTAGEM ===");
            if (Aplicacao.LerArquivo(aplicacao, montagem, ".SLDASM", LeituraDados_Montagem.LerMontagem) != 0)
                completo = false;

            Console.WriteLine($"\n=== HIERARQUIA DA MONTAGEM: \"{Path.GetFileName(montagem)}\" ===");
            var pecasDaMontagem = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (Aplicacao.LerArquivo(aplicacao, montagem, ".SLDASM",
                (app, caminho) => Hierarquia_Montagem.LerHierarquia(app, caminho, pecasDaMontagem)) != 0)
                completo = false;

            pecasReferenciadas.UnionWith(pecasDaMontagem);
            if (!ExibirPecas(aplicacao, pecasDaMontagem))
                completo = false;
        }

        // Inclui arquivos de peça da pasta que não foram encontrados nas hierarquias.
        pecas.ExceptWith(pecasReferenciadas);
        if (pecas.Count > 0)
        {
            Console.WriteLine("\n=== PEÇAS AVULSAS DA PASTA ===");
            if (!ExibirPecas(aplicacao, pecas))
                completo = false;
        }
        else if (montagens.Count == 0)
        {
            Console.WriteLine("Nenhum arquivo .SLDASM ou .SLDPRT encontrado.");
        }

        Console.WriteLine(completo ? "\nExtração concluída." : "\nExtração concluída com falhas; confira as mensagens acima.");
        return completo ? 0 : 1;
    }

    private static bool ExibirPecas(SwDMApplication aplicacao, IEnumerable<string> caminhos)
    {
        Console.WriteLine("\n=== DADOS DAS PEÇAS ===");
        bool completo = true;
        int numero = 0;
        foreach (string caminho in caminhos.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
        {
            if (numero > 0)
            {
                Console.WriteLine();
                Console.WriteLine();
                Console.WriteLine();
            }
            Console.WriteLine($"{++numero}. {Path.GetFileName(caminho)}");
            Console.WriteLine($"Caminho: {caminho}");
            if (Aplicacao.LerArquivo(aplicacao, caminho, ".SLDPRT", LeituraDados_Peça.LerPeca) != 0)
                completo = false;
        }
        if (numero == 0)
            Console.WriteLine("Nenhuma peça externa encontrada nesta montagem.");
        return completo;
    }

    private static bool BuscarArquivos(string pasta, List<string> montagens, ISet<string> pecas)
    {
        bool completo = true;
        try
        {
            foreach (string arquivo in Directory.GetFiles(pasta))
            {
                // Ignora arquivos temporários de bloqueio criados pelo SOLIDWORKS.
                if (Path.GetFileName(arquivo).StartsWith("~$"))
                    continue;
                string extensao = Path.GetExtension(arquivo);
                if (extensao.Equals(".SLDASM", StringComparison.OrdinalIgnoreCase))
                    montagens.Add(arquivo);
                else if (extensao.Equals(".SLDPRT", StringComparison.OrdinalIgnoreCase))
                    pecas.Add(arquivo);
            }

            foreach (string subpasta in Directory.GetDirectories(pasta))
            {
                // Não segue atalhos/junções, evitando ciclos e saídas da pasta escolhida.
                if ((File.GetAttributes(subpasta) & FileAttributes.ReparsePoint) != 0)
                    continue;
                if (!BuscarArquivos(subpasta, montagens, pecas))
                    completo = false;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Não foi possível concluir a busca em: {pasta}");
            completo = false;
        }
        return completo;
    }
}
