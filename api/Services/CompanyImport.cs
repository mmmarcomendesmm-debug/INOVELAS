using System.Data;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace InovElas;

/// <summary>Imports the private registry without replacing existing business profiles.</summary>
public static class CompanyImport
{
    public const int MaxRecords = 5000;

    public sealed record ImportResult(int Received, int Duplicates, int Existing, int Imported);

    public sealed class ValidationException : Exception
    {
        public ValidationException(string message) : base(message) { }
    }

    /// <summary>
    /// Validates the complete batch before opening a transaction. Duplicate CNPJs with
    /// identical normalized data count once; conflicting duplicates reject the batch.
    /// Existing database entries are retained without any changes.
    /// </summary>
    public static async Task<ImportResult> ImportAsync(
        AppDb db,
        IReadOnlyCollection<Bootstrap.SeedCompany>? records,
        CancellationToken ct = default)
    {
        if (records is null || records.Count is < 1 or > MaxRecords)
            throw new ValidationException($"Envie entre 1 e {MaxRecords} registros por importação.");

        var unique = new Dictionary<string, Bootstrap.SeedCompany>(StringComparer.Ordinal);
        var signatures = new Dictionary<string, string>(StringComparer.Ordinal);
        int index = 0, duplicates = 0;
        foreach (var record in records)
        {
            ct.ThrowIfCancellationRequested();
            index++;
            if (record is null)
                throw new ValidationException($"Registro {index}: dados ausentes.");

            var normalized = Normalize(record, index);
            var signature = JsonSerializer.Serialize(normalized);
            if (unique.ContainsKey(normalized.Cnpj))
            {
                if (!StringComparer.Ordinal.Equals(signatures[normalized.Cnpj], signature))
                    throw new ValidationException($"Registro {index}: CNPJ repetido com dados divergentes no lote.");
                duplicates++;
                continue;
            }

            unique.Add(normalized.Cnpj, normalized);
            signatures.Add(normalized.Cnpj, signature);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var cnpjs = unique.Keys.ToList();
        var existing = await db.Companies.AsNoTracking()
            .Where(company => cnpjs.Contains(company.Cnpj))
            .Select(company => company.Cnpj)
            .ToListAsync(ct);
        var known = existing.ToHashSet(StringComparer.Ordinal);
        var entries = unique.Values.Where(record => !known.Contains(record.Cnpj)).Select(ToCompany).ToList();

        if (entries.Count > 0)
        {
            db.Companies.AddRange(entries);
            await db.SaveChangesAsync(ct);
        }

        await transaction.CommitAsync(ct);
        return new ImportResult(records.Count, duplicates, known.Count, entries.Count);
    }

    private static Bootstrap.SeedCompany Normalize(Bootstrap.SeedCompany record, int index)
    {
        var cnpj = NumericCode(record.Cnpj, 14, index, "CNPJ");
        if (!ValidCnpj(cnpj))
            throw new ValidationException($"Registro {index}: CNPJ inválido.");

        var name = Clean(record.Nome, 240, index, "nome");
        if (name.Length < 2 || !name.Any(char.IsLetter))
            throw new ValidationException($"Registro {index}: nome empresarial inválido.");

        var cnae = NumericCode(record.Cnae, 7, index, "CNAE principal");
        var secondary = record.Secundarios ?? new List<string>();
        if (secondary.Count > 100)
            throw new ValidationException($"Registro {index}: quantidade de CNAEs secundários inválida.");
        var secondaryCodes = secondary.Select(code => NumericCode(code, 7, index, "CNAE secundário"))
            .Distinct(StringComparer.Ordinal).OrderBy(code => code, StringComparer.Ordinal).ToList();

        return record with
        {
            Cnpj = cnpj,
            Nome = name,
            Cnae = cnae,
            Atividade = Clean(record.Atividade, 4000, index, "atividade"),
            Secundarios = secondaryCodes,
            Categoria = Clean(record.Categoria, 100, index, "categoria"),
            Telefone = Clean(record.Telefone, 100, index, "telefone"),
            Email = Clean(record.Email, 254, index, "e-mail"),
            Bairro = Clean(record.Bairro, 240, index, "bairro"),
            Regiao = Clean(record.Regiao, 240, index, "região"),
            Municipio = Clean(record.Municipio, 240, index, "município"),
            Uf = Clean(record.Uf, 2, index, "UF").ToUpperInvariant(),
            Cep = Clean(record.Cep, 20, index, "CEP"),
            Endereco = Clean(record.Endereco, 2000, index, "endereço"),
            Status_revisao = Clean(record.Status_revisao, 120, index, "situação de revisão"),
            Competencia = Clean(record.Competencia, 20, index, "competência"),
            Abertura = Clean(record.Abertura, 40, index, "data de abertura"),
            Mei_status = Clean(record.Mei_status, 100, index, "situação MEI"),
            Registro_status = Clean(record.Registro_status, 100, index, "situação cadastral")
        };
    }

    private static Company ToCompany(Bootstrap.SeedCompany record)
    {
        // Only the explicitly selected source group is initially public. Unknown
        // review labels stay private for administrative review.
        bool selected = record.Status_revisao == "Selecionado por nome; titularidade não verificada";
        return new Company
        {
            Cnpj = record.Cnpj, Name = record.Nome, Cnae = record.Cnae,
            Activity = record.Atividade, OpenedAt = record.Abertura,
            MeiStatus = record.Mei_status, RegistrationStatus = record.Registro_status,
            SecondaryCnaesJson = JsonSerializer.Serialize(record.Secundarios),
            Category = record.Categoria, Region = record.Regiao, Neighborhood = record.Bairro,
            City = record.Municipio, State = record.Uf, Zip = record.Cep, FullAddress = record.Endereco,
            ContactEmail = record.Email, ContactPhone = record.Telefone,
            ReviewStatus = selected ? "selected" : "review",
            OwnerId = null, OwnerStatus = "unclaimed", IsPublished = selected, ContactPublic = false
        };
    }

    private static string Clean(string? value, int maximumLength, int index, string field)
    {
        string cleaned = value?.Trim() ?? "";
        if (cleaned.Length > maximumLength || cleaned.Any(char.IsControl))
            throw new ValidationException($"Registro {index}: campo {field} inválido.");
        return cleaned;
    }

    private static string NumericCode(string? value, int length, int index, string field)
    {
        string raw = value?.Trim() ?? "";
        if (raw.Any(character => !IsDigit(character) && character is not ('.' or '/' or '-' or ' ')))
            throw new ValidationException($"Registro {index}: {field} inválido.");
        string digits = new(raw.Where(IsDigit).ToArray());
        if (digits.Length != length)
            throw new ValidationException($"Registro {index}: {field} inválido.");
        return digits;
    }

    private static bool IsDigit(char value) => value is >= '0' and <= '9';

    private static bool ValidCnpj(string cnpj)
    {
        if (cnpj.Length != 14 || cnpj.All(character => character == cnpj[0])) return false;
        int Check(int length, int[] weights)
        {
            int sum = 0;
            for (int i = 0; i < length; i++) sum += (cnpj[i] - '0') * weights[i];
            int remainder = sum % 11;
            return remainder < 2 ? 0 : 11 - remainder;
        }
        return Check(12, new[] { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 }) == cnpj[12] - '0'
            && Check(13, new[] { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 }) == cnpj[13] - '0';
    }
}
