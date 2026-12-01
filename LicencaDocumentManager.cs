using System;
using System.IO;
using SolidWorks.Interop.swdocumentmgr;

namespace MeuPrimeiroProjeto;

// Centraliza a leitura da licença e sua validação pela API do Document Manager.
internal static class LicencaDocumentManager
{
    private const string NomeVariavelChave = "SOLIDWORKS_DM_LICENSE_KEY";

    // Devolve a conexão pronta, sem expor a chave ao código de leitura da peça.
    // Falhas de leitura do .env ou da API são tratadas pelo ponto de entrada.
    public static SwDMApplication CriarAplicacao()
    {
        string? chave = CarregarChave();
        if (string.IsNullOrWhiteSpace(chave))
        {
            throw new InvalidOperationException(
                $"Preencha {NomeVariavelChave} no arquivo .env na raiz do projeto.");
        }

        // A própria API valida a licença; verificar apenas o texto não seria suficiente.
        SwDMClassFactory fabrica = new SwDMClassFactory();
        SwDMApplication? aplicacao = fabrica.GetApplication(chave.Trim());
        if (aplicacao is null)
        {
            throw new InvalidOperationException(
                "Não foi possível criar a conexão. Confira a chave do Document Manager.");
        }

        return aplicacao;
    }

    // Leitor simples de KEY=VALUE: aceita linhas vazias, comentários com #
    // e valores entre aspas. Não faz expansão de variáveis.
    private static string? CarregarChave()
    {
        string? chave = Environment.GetEnvironmentVariable(NomeVariavelChave);
        string arquivoEnv = Path.Combine(Directory.GetCurrentDirectory(), ".env");
        if (!File.Exists(arquivoEnv))
            return chave;

        // Execute dotnet run na raiz do projeto para localizar o .env.
        // A chave do arquivo tem prioridade sobre a variável do terminal.
        foreach (string linha in File.ReadLines(arquivoEnv))
        {
            string texto = linha.Trim();
            if (texto.Length == 0 || texto.StartsWith("#"))
                continue;

            int separador = texto.IndexOf('=');
            if (separador < 0 || texto[..separador].Trim() != NomeVariavelChave)
                continue;

            chave = texto[(separador + 1)..].Trim();
            if (chave.Length >= 2 &&
                ((chave[0] == '"' && chave[^1] == '"') ||
                 (chave[0] == '\'' && chave[^1] == '\'')))
            {
                chave = chave[1..^1];
            }
        }

        return chave;
    }

}
