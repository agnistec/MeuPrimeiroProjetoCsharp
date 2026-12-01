using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using SolidWorks.Interop.swdocumentmgr;

namespace MeuPrimeiroProjeto;

// Agrupa ocorrências iguais sob cada pai, preservando a estrutura da montagem.
internal static class Hierarquia_Montagem
{
    public static int LerHierarquia(SwDMApplication aplicacao, string caminho,
        ISet<string> caminhosPecas)
    {
        SwDMDocument? documento = aplicacao.GetDocument(
            caminho, SwDmDocumentType.swDmDocumentAssembly, true, out SwDmDocumentOpenError erro);
        if (documento is null)
        {
            Console.WriteLine($"Não foi possível abrir a hierarquia. Erro: {erro}");
            return 1;
        }

        try
        {
            SwDMSearchOption busca = aplicacao.GetSearchOptionObject();
            busca.SearchFilters = (int)(SwDmSearchFilters.SwDmSearchExternalReference |
                SwDmSearchFilters.SwDmSearchRootAssemblyFolder |
                SwDmSearchFilters.SwDmSearchForPart |
                SwDmSearchFilters.SwDmSearchForAssembly);
            busca.AddSearchPath(Path.GetDirectoryName(Path.GetFullPath(caminho))!);

            // Na raiz usamos a configuração ativa salva; nos filhos, a configuração
            // referenciada pela ocorrência na montagem pai.
            string configuracao = documento.ConfigurationManager.GetActiveConfigurationName();
            Console.WriteLine($"{Path.GetFileName(caminho)} [configuração: {configuracao}]");
            return ExibirFilhos(documento, configuracao, busca, 1, caminhosPecas,
                Path.GetDirectoryName(Path.GetFullPath(caminho))!) ? 0 : 1;
        }
        finally
        {
            documento.CloseDoc();
        }
    }

    private static bool ExibirFilhos(SwDMDocument documento, string nomeConfiguracao,
        SwDMSearchOption busca, int nivel, ISet<string> caminhosPecas, string pastaMontagem)
    {
        string recuo = new string(' ', nivel * 2);
        // Limita referências circulares ou estruturas excessivamente profundas.
        if (nivel > 64)
        {
            Console.WriteLine($"{recuo}[Limite de profundidade atingido; ramo incompleto.]");
            return false;
        }

        SwDMConfigurationMgr gerenciador = documento.ConfigurationManager;
        gerenciador.GetConfigurationNames();
        SwDMConfiguration? configuracao = gerenciador.GetConfigurationByName(nomeConfiguracao);
        if (configuracao is null)
        {
            Console.WriteLine($"{recuo}[Configuração não encontrada: {nomeConfiguracao}]");
            return false;
        }

        if (((SwDMConfiguration2)configuracao).GetComponents() is not Array componentes || componentes.Length == 0)
        {
            Console.WriteLine($"{recuo}(sem componentes)");
            return true;
        }

        bool completo = true;
        // A identidade usa o caminho completo, não apenas o nome exibido:
        // arquivos homônimos de pastas diferentes não devem ser somados.
        // QTDE é local: quantidade por unidade da montagem pai.
        var grupos = new Dictionary<(string Caminho, string Configuracao, SwDmDocumentType Tipo, bool Suprimido),
            (SwDMComponent4 Componente, int Quantidade, string NomeArquivo)>();
        foreach (SwDMComponent4 componente in componentes)
        {
            try
            {
                string caminho = ((SwDMComponent6)componente).PathName;
                string nomeArquivo = $"{componente.Name} [referência não resolvida]";
                // Name é o nome da ocorrência salvo no pai e pode continuar antigo.
                // Resolve o documento antes de nomear e agrupar pelo arquivo atual.
                if (!componente.IsSuppressed())
                {
                    busca.AddSearchPath(pastaMontagem);
                    SwDMDocument? arquivo = componente.GetDocument2(true, busca, out SwDmDocumentOpenError erroNome);
                    if (arquivo is not null)
                    {
                        try
                        {
                            caminho = Path.GetFullPath(arquivo.FullName);
                            nomeArquivo = Path.GetFileNameWithoutExtension(caminho);
                        }
                        finally
                        {
                            arquivo.CloseDoc();
                        }
                    }
                    else
                    {
                        nomeArquivo += $" ({erroNome})";
                        completo = false;
                    }
                }
                // Sem caminho, mantém a ocorrência separada para não somar arquivos incertos.
                string identidade = string.IsNullOrWhiteSpace(caminho)
                    ? Guid.NewGuid().ToString()
                    : caminho.Replace('/', '\\').ToUpperInvariant();
                var chave = (identidade, componente.ConfigurationName,
                    componente.DocumentType, componente.IsSuppressed());
                if (grupos.TryGetValue(chave, out var grupo))
                    grupos[chave] = (grupo.Componente, grupo.Quantidade + 1, grupo.NomeArquivo);
                else
                    grupos.Add(chave, (componente, 1, nomeArquivo));
            }
            catch (COMException ex)
            {
                Console.WriteLine($"{recuo}[Falha ao agrupar componente: 0x{ex.HResult:X8}]");
                completo = false;
            }
        }

        foreach (var grupo in grupos.Values)
        {
            SwDMComponent4 componente = grupo.Componente;
            try
            {
                bool montagem = componente.DocumentType == SwDmDocumentType.swDmDocumentAssembly;
                bool suprimido = componente.IsSuppressed();
                Console.WriteLine($"{recuo}+-- {grupo.NomeArquivo} [{(montagem ? "montagem" : "peça")}; configuração: {componente.ConfigurationName}; QTDE: {grupo.Quantidade}]" +
                    (suprimido ? " [suprimido]" : ""));

                // Componentes suprimidos permanecem visíveis na árvore, mas não são lidos.
                if (suprimido)
                    continue;

                string caminhoComponente = ((SwDMComponent6)componente).PathName;
                if (!montagem)
                {
                    if (componente.IsVirtual || string.IsNullOrWhiteSpace(caminhoComponente))
                    {
                        Console.WriteLine($"{recuo}    [Peça sem arquivo externo; leitura de propriedades indisponível.]");
                        completo = false;
                    }
                    else
                    {
                        // PathName pode conter a localização antiga gravada na referência.
                        // Resolve o componente pela API e usa o caminho do documento encontrado.
                        busca.AddSearchPath(pastaMontagem);
                        SwDMDocument? peca = componente.GetDocument2(true, busca, out SwDmDocumentOpenError erroPeca);
                        if (peca is null)
                        {
                            Console.WriteLine($"{recuo}    [Não foi possível localizar a peça: {erroPeca}; referência: {caminhoComponente}]");
                            completo = false;
                        }
                        else
                        {
                            try
                            {
                                caminhosPecas.Add(Path.GetFullPath(peca.FullName));
                            }
                            finally
                            {
                                peca.CloseDoc();
                            }
                        }
                    }
                    continue;
                }

                busca.AddSearchPath(pastaMontagem);
                SwDMDocument? filho = componente.GetDocument2(true, busca, out SwDmDocumentOpenError erro);
                if (filho is null)
                {
                    Console.WriteLine($"{recuo}    [Não foi possível ler os filhos: {erro}]");
                    completo = false;
                    continue;
                }

                try
                {
                    string pastaFilho = Path.GetDirectoryName(Path.GetFullPath(filho.FullName))!;
                    if (!ExibirFilhos(filho, componente.ConfigurationName, busca, nivel + 1,
                        caminhosPecas, pastaFilho))
                        completo = false;
                }
                finally
                {
                    filho.CloseDoc();
                }
            }
            catch (COMException ex)
            {
                // Uma referência indisponível não impede a leitura dos demais irmãos.
                Console.WriteLine($"{recuo}[Falha neste componente: 0x{ex.HResult:X8}]");
                completo = false;
            }
        }

        return completo;
    }
}
