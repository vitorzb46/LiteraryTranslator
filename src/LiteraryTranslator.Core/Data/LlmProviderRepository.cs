using LiteraryTranslator.Core.Models;
using Microsoft.Data.Sqlite;

namespace LiteraryTranslator.Core.Data;

public sealed class LlmProviderRepository
{
    private const string SelectColumns =
        "id, name, endpoint, model, is_active, input_price_per_million, output_price_per_million";

    private readonly AppDatabase _db;

    public LlmProviderRepository(AppDatabase db) => _db = db;

    public long Create(LlmProvider provider)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO llm_providers (name, endpoint, model, is_active, input_price_per_million, output_price_per_million)
            VALUES ($name, $endpoint, $model, $active, $input, $output);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$name", provider.Name);
        command.Parameters.AddWithValue("$endpoint", provider.Endpoint);
        command.Parameters.AddWithValue("$model", provider.Model);
        command.Parameters.AddWithValue("$active", provider.IsActive ? 1 : 0);
        command.Parameters.AddWithValue("$input", provider.InputPricePerMillion);
        command.Parameters.AddWithValue("$output", provider.OutputPricePerMillion);
        provider.Id = (long)(command.ExecuteScalar() ?? 0L);
        return provider.Id;
    }

    public void Update(LlmProvider provider)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE llm_providers
            SET name = $name, endpoint = $endpoint, model = $model,
                input_price_per_million = $input, output_price_per_million = $output
            WHERE id = $id;
            """;
        command.Parameters.AddWithValue("$name", provider.Name);
        command.Parameters.AddWithValue("$endpoint", provider.Endpoint);
        command.Parameters.AddWithValue("$model", provider.Model);
        command.Parameters.AddWithValue("$input", provider.InputPricePerMillion);
        command.Parameters.AddWithValue("$output", provider.OutputPricePerMillion);
        command.Parameters.AddWithValue("$id", provider.Id);
        command.ExecuteNonQuery();
    }

    public void Delete(long id)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM llm_providers WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    public LlmProvider? Get(long id)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM llm_providers WHERE id = $id;";
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public LlmProvider? GetByName(string name)
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM llm_providers WHERE name = $name;";
        command.Parameters.AddWithValue("$name", name);
        using var reader = command.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public LlmProvider? GetActive()
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM llm_providers WHERE is_active = 1 LIMIT 1;";
        using var reader = command.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public IReadOnlyList<LlmProvider> GetAll()
    {
        using var connection = _db.Open();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {SelectColumns} FROM llm_providers ORDER BY name;";
        using var reader = command.ExecuteReader();

        var providers = new List<LlmProvider>();
        while (reader.Read())
        {
            providers.Add(Map(reader));
        }

        return providers;
    }

    public void SetActive(long id)
    {
        using var connection = _db.Open();
        using var transaction = connection.BeginTransaction();

        using (var clear = connection.CreateCommand())
        {
            clear.Transaction = transaction;
            clear.CommandText = "UPDATE llm_providers SET is_active = 0;";
            clear.ExecuteNonQuery();
        }

        using (var set = connection.CreateCommand())
        {
            set.Transaction = transaction;
            set.CommandText = "UPDATE llm_providers SET is_active = 1 WHERE id = $id;";
            set.Parameters.AddWithValue("$id", id);
            set.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    private static LlmProvider Map(SqliteDataReader reader) => new()
    {
        Id = reader.GetInt64(0),
        Name = reader.GetString(1),
        Endpoint = reader.GetString(2),
        Model = reader.GetString(3),
        IsActive = reader.GetInt64(4) != 0,
        InputPricePerMillion = reader.GetDouble(5),
        OutputPricePerMillion = reader.GetDouble(6)
    };
}
