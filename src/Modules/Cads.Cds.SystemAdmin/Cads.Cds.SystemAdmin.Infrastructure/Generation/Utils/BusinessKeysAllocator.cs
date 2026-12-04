using Cads.Cds.BuildingBlocks.Infrastructure.Database.Abstractions;
using Cads.Cds.BuildingBlocks.Infrastructure.Database.Factories;
using Cads.Cds.SystemAdmin.Application.Generation.Utils;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Cads.Cds.SystemAdmin.Infrastructure.Generation.Utils;

public class BusinessKeysAllocator(IPostgresDataSourceFactory factory) : IBusinessKeysAllocator
{
    private const string SequenceName = "cads.e2e_business_key_seq";

    public async Task<IReadOnlyList<decimal>> AllocateAsync(int rowCount, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(rowCount);

        if (rowCount == 0)
        {
            return [];
        }

        var dataSource = factory.CreateDataSource(PostgresDataSourceFactory.DefaultConnectionIdentifier);
        await using var connection = await dataSource.OpenConnectionAsync(ct);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT nextval(@sequence_name::regclass) FROM generate_series(1, @row_count)";
        command.Parameters.AddWithValue("sequence_name", SequenceName);
        command.Parameters.AddWithValue("row_count", rowCount);

        var keys = new List<decimal>(rowCount);
        await using var reader = await command.ExecuteReaderAsync(ct);

        while (await reader.ReadAsync(ct))
        {
            keys.Add(Convert.ToDecimal(reader.GetInt64(0)));
        }

        return keys;
    }
}
