using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Dapper;

namespace Blend.DataService.BlendCreation;

public sealed class StoresInstructionRecord
{
    public int Id { get; set; }
    public int BlendId { get; set; }
    public string Instruction { get; set; } = string.Empty;
}

public interface IStoresInstructionDataService
{
    IReadOnlyList<StoresInstructionRecord> Get(int blendId, int companyId);
    IReadOnlyList<StoresInstructionRecord> Add(int blendId, int companyId, string instruction);
    IReadOnlyList<StoresInstructionRecord> Remove(int blendId, int companyId, int instructionId);
}

public sealed class StoresInstructionDataService(Func<IDbConnection> connectionFactory) : IStoresInstructionDataService
{
    public IReadOnlyList<StoresInstructionRecord> Get(int blendId, int companyId) =>
        InOwnedBlend(blendId, companyId, (connection, transaction) => Read(connection, transaction, blendId));

    public IReadOnlyList<StoresInstructionRecord> Add(int blendId, int companyId, string instruction) =>
        InOwnedBlend(blendId, companyId, (connection, transaction) =>
        {
            var valid = connection.QuerySingle<int>(
                "SELECT CASE WHEN DATALENGTH(CONVERT(varchar(max), @Instruction)) <= 200 AND CONVERT(nvarchar(max), CONVERT(varchar(max), @Instruction)) COLLATE Latin1_General_100_BIN2 = @Instruction COLLATE Latin1_General_100_BIN2 THEN 1 ELSE 0 END",
                new { Instruction = instruction }, transaction);
            if (valid != 1) throw new ArgumentException("The instruction cannot be stored without exceeding the database limit or losing characters.", nameof(instruction));
            var parameters = new DynamicParameters();
            parameters.Add("BlendId", blendId, DbType.Int32);
            parameters.Add("Instruction", instruction, DbType.AnsiString, size: 200);
            connection.Execute("trn_BlendStoresInsructionInsert", parameters, transaction, commandType: CommandType.StoredProcedure);
            return Read(connection, transaction, blendId);
        });

    public IReadOnlyList<StoresInstructionRecord> Remove(int blendId, int companyId, int instructionId) =>
        InOwnedBlend(blendId, companyId, (connection, transaction) =>
        {
            var found = connection.QuerySingleOrDefault<int?>(
                "SELECT Id FROM dbo.storesinstructions WITH (UPDLOCK, HOLDLOCK) WHERE Id = @InstructionId AND BlendId = @BlendId",
                new { InstructionId = instructionId, BlendId = blendId }, transaction);
            if (found is null) throw new InvalidOperationException("The instruction is no longer available for this blend. Reopen the window and try again.");
            connection.Execute("trn_BlendStoresInsructionDelete", new { Id = instructionId }, transaction, commandType: CommandType.StoredProcedure);
            return Read(connection, transaction, blendId);
        });

    private static IReadOnlyList<StoresInstructionRecord> Read(IDbConnection connection, IDbTransaction transaction, int blendId) =>
        connection.Query<StoresInstructionRecord>("trn_BlendStoresInsructionGet", new { BlendId = blendId }, transaction, commandType: CommandType.StoredProcedure).ToArray();

    private IReadOnlyList<StoresInstructionRecord> InOwnedBlend(int blendId, int companyId, Func<IDbConnection, IDbTransaction, IReadOnlyList<StoresInstructionRecord>> operation)
    {
        using var connection = connectionFactory();
        connection.Open();
        using var transaction = connection.BeginTransaction(IsolationLevel.Serializable);
        var owned = connection.QuerySingleOrDefault<int?>(
            "SELECT Id FROM dbo.blend_header WITH (HOLDLOCK) WHERE Id = @BlendId AND CompanyId = @CompanyId",
            new { BlendId = blendId, CompanyId = companyId }, transaction);
        if (owned is null) throw new InvalidOperationException("The blend is no longer available for this company.");
        var result = operation(connection, transaction);
        transaction.Commit();
        return result;
    }
}
