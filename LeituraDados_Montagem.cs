using System;
using System.IO;

using SolidWorks.Interop.swdocumentmgr;

namespace MeuPrimeiroProjeto;

// Leitura das propriedades gerais de uma montagem em modo somente leitura.
internal static class LeituraDados_Montagem
{

    public static int LerMontagem(SwDMApplication aplicacao, string caminho)
    {
        // O terceiro argumento (true) abre a montagem em modo somente leitura.
        SwDMDocument? documento = aplicacao.GetDocument(
            caminho, SwDmDocumentType.swDmDocumentAssembly, true, out SwDmDocumentOpenError erro);

        if (documento is null)
        {
            Console.WriteLine($"Não foi possível abrir a montagem. Erro: {erro}");
            return 1;
        }

        try
        {
            Console.WriteLine($"Montagem aberta: {Path.GetFileName(caminho)}");
            ExibirPropriedades(documento);
            return 0;
        }
        finally
        {
            // Fecha o documento mesmo se ocorrer uma falha durante a leitura.
            documento.CloseDoc();
        }
    }

    // Lê propriedades gerais do documento; propriedades de configurações
    // específicas devem ser consultadas separadamente.
    private static void ExibirPropriedades(SwDMDocument documento)
    {
        Console.WriteLine("Propriedades personalizadas do documento (valor avaliado salvo):");
        if (documento.GetCustomPropertyNames() is not Array nomes || nomes.Length == 0)
        {
            Console.WriteLine("Nenhuma propriedade personalizada no nível do documento.");
            return;
        }

        SwDMDocument5 documentoComValores = (SwDMDocument5)documento;
        foreach (string nome in nomes)
        {
            // O valor avaliado vem do último salvamento no SOLIDWORKS.
            // O Document Manager não recalcula expressões de material ou massa.
            // O último parâmetro seria a expressão vinculada; aqui ela é descartada.
            string valor = documentoComValores.GetCustomPropertyValues(
                nome, out SwDmCustomInfoType tipo, out _);
            Console.WriteLine($"  {nome} = {valor} (tipo: {tipo})");
        }
    }
}
