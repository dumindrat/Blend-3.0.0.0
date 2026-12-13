using System.Collections;
using System.Data;
using System.Diagnostics.CodeAnalysis;
using Blend.DataService.BlendCreation;
using Blend.DataService.Mapping;
using Blend.DataService.RejectLines;

namespace Blend.DataService.Tests.BlendCreation;

[TestClass]
public sealed class BlendCreationTransactionTests
{
    [TestMethod]
    public void AdjustmentHistoryQueryScopesStockAndCompanyAndMapsRows()
    {
        var connection = new FakeConnection();
        var service = new RejectLineDataService(new UnusedMapper(), () => connection);
        var row = service.GetAdjustments(20, 2).Single();
        Assert.AreEqual((7, 2m, 40m, "Reject", "Damaged", "Default", "operator"), (row.AdjustmentId, row.Packs, row.Qty, row.AdjustmentType, row.Reason, row.Status, row.User));
        Assert.AreEqual(0, row.StatusId);
        CollectionAssert.AreEqual(new byte[8], row.RowVersion);
        StringAssert.Contains(connection.Queries.Single(), "h.CompanyId = @CompanyId");
        StringAssert.Contains(connection.Queries.Single(), "a.StockId = @StockId");
        StringAssert.Contains(connection.Queries.Single(), "s.StockItemId = a.PurchaseId");
        Assert.AreEqual(20, connection.QueryArguments.Single()["StockId"]);
        Assert.AreEqual(2, connection.QueryArguments.Single()["CompanyId"]);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetAdjustments(0, 2));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetAdjustments(20, 0));
    }

    [TestMethod]
    public void CreateAndDeleteCommitAllRequiredWrites()
    {
        var connection = new FakeConnection();
        var service = Service(connection);
        var number = service.CreateBlend(new BlendRecord { CompanyId = 2, Contract = 3, Standard = 4, User = "user", DateOfCompletion = "2026-01-01", IsAutoDocNo = true }, doc => $"{doc.DocNo:D4}{doc.Prefix}");
        Assert.AreEqual("0042B", number);
        Assert.IsTrue(connection.Transaction!.Committed);
        CollectionAssert.AreEqual(new[] { "trn_BlendInsert", "trn_DocumentNoGenerate", "trn_BlendCategorizeInsert", "trn_TeaStockInsert" }, connection.Commands);
        Assert.AreEqual(42, connection.Arguments[2]["BlendId"]);
        Assert.AreEqual("0042B Blend Balance", connection.Arguments[3]["stkItemName"]);
        Assert.AreEqual(2, connection.Arguments[1]["CompanyId"]);
        var deletion = new FakeConnection();
        Service(deletion).DeleteBlend(42);
        Assert.IsTrue(deletion.Transaction!.Committed);
        CollectionAssert.AreEqual(new[] { "trn_BlendCategorizeDelete", "trn_BlendDelete", "trn_TeaStockDelete" }, deletion.Commands);
    }

    [TestMethod]
    public void FailedStockWriteRollsBackCreation()
    {
        var connection = new FakeConnection { FailCommand = "trn_TeaStockInsert" };
        Assert.ThrowsExactly<InvalidOperationException>(() => Service(connection).CreateBlend(new BlendRecord { BlendNo = "MANUAL", CompanyId = 2 }, _ => "unused"));
        Assert.IsTrue(connection.Transaction!.RolledBack);
        Assert.IsFalse(connection.Transaction.Committed);
        Assert.IsTrue(connection.Commands.Contains("trn_DocumentNoGenerate"));
    }

    [TestMethod]
    public void AddAndRemoveUseOppositeQuantityAndLogTypes()
    {
        var item = Item();
        var add = new FakeConnection();
        Service(add).AddItem(item);
        Assert.IsTrue(add.Transaction!.Committed);
        CollectionAssert.AreEqual(new[] { "trn_BlendItemAdd", "trn_TeaStockRemove", "trn_BlendCategorizeUpdateLineQty", "trn_TeaStockUpdateByStockIdAndType", "trn_BlendLogInsert", "trn_BlendAdditionDeletion" }, add.Commands);
        Assert.AreEqual(20L, add.Arguments[0]["StockItemId"]);
        Assert.AreEqual(8m, add.Arguments[2]["BLineQty"]);
        Assert.AreEqual(1, add.Arguments[5]["TransType"]);
        var remove = new FakeConnection();
        item.Packs = 99; item.BlendQty = 100; item.ItemName = "displayed name";
        Service(remove).RemoveItem(item);
        Assert.IsTrue(remove.Transaction!.Committed);
        Assert.AreEqual("trn_BlendItemRemove", remove.Commands[0]);
        Assert.AreEqual("trn_TeaStockUpdate", remove.Commands[1]);
        Assert.AreEqual(2m, remove.Arguments[1]["stkPacks"]);
        Assert.AreEqual(8m, remove.Arguments[1]["stkQty"]);
        Assert.AreEqual("stored name", remove.Arguments[4]["ItemName"]);
        Assert.AreEqual(-8m, remove.Arguments[2]["BLineQty"]);
        Assert.AreEqual(-1, remove.Arguments[5]["TransType"]);
    }

    [TestMethod]
    public void FailureOrChangedDetailRollsBackAndInvalidItemsNeverOpenConnection()
    {
        var failed = new FakeConnection { FailCommand = "trn_BlendAdditionDeletion" };
        Assert.ThrowsExactly<InvalidOperationException>(() => Service(failed).AddItem(Item()));
        Assert.IsTrue(failed.Transaction!.RolledBack);
        var changed = new FakeConnection { DetailExists = false };
        Assert.ThrowsExactly<InvalidOperationException>(() => Service(changed).RemoveItem(Item()));
        Assert.IsTrue(changed.Transaction!.RolledBack);
        Assert.HasCount(0, changed.Commands);
        var invalid = Item(); invalid.BlendQty = -1;
        var unused = new FakeConnection();
        Assert.ThrowsExactly<ArgumentException>(() => Service(unused).AddItem(invalid));
        Assert.IsNull(unused.Transaction);
        invalid = Item(); invalid.RowVersion = null;
        Assert.ThrowsExactly<ArgumentException>(() => Service(unused).RemoveItem(invalid));
    }

    [TestMethod]
    public void StoresInstructionsUseScopedLocksAndLegacyProceduresInOneTransaction()
    {
        var connection = new FakeConnection();
        var service = new StoresInstructionDataService(() => connection);
        var items = service.Add(10, 2, "Keep dry");
        Assert.IsTrue(connection.Transaction!.Committed);
        Assert.HasCount(1, items);
        Assert.AreEqual("Keep dry", items[0].Instruction);
        CollectionAssert.AreEqual(new[] { "trn_BlendStoresInsructionInsert" }, connection.Commands);
        Assert.AreEqual(10, connection.Arguments[0]["BlendId"]);
        Assert.AreEqual("Keep dry", connection.Arguments[0]["Instruction"]);
        Assert.IsTrue(connection.Queries.Any(q => q.Contains("blend_header WITH (HOLDLOCK)") && q.Contains("CompanyId = @CompanyId")));
        Assert.IsTrue(connection.Queries.Contains("trn_BlendStoresInsructionGet"));

        var deletion = new FakeConnection();
        new StoresInstructionDataService(() => deletion).Remove(10, 2, 11);
        Assert.IsTrue(deletion.Transaction!.Committed);
        Assert.IsTrue(deletion.Queries.Any(q => q.Contains("storesinstructions WITH (UPDLOCK, HOLDLOCK)") && q.Contains("BlendId = @BlendId")));
        Assert.AreEqual("trn_BlendStoresInsructionDelete", deletion.Commands.Single());
        Assert.AreEqual(11, deletion.Arguments.Single()["Id"]);
    }

    [TestMethod]
    public void StoresInstructionsRejectUnownedOrMissingRowsAndRollBackFailedWrites()
    {
        var unowned = new FakeConnection { OwnedBlend = false };
        Assert.ThrowsExactly<InvalidOperationException>(() => new StoresInstructionDataService(() => unowned).Get(10, 2));
        Assert.IsTrue(unowned.Transaction!.RolledBack);
        Assert.IsFalse(unowned.Queries.Contains("trn_BlendStoresInsructionGet"));
        var missing = new FakeConnection { InstructionExists = false };
        Assert.ThrowsExactly<InvalidOperationException>(() => new StoresInstructionDataService(() => missing).Remove(10, 2, 11));
        Assert.IsTrue(missing.Transaction!.RolledBack);
        Assert.HasCount(0, missing.Commands);
        var failed = new FakeConnection { FailCommand = "trn_BlendStoresInsructionInsert" };
        Assert.ThrowsExactly<InvalidOperationException>(() => new StoresInstructionDataService(() => failed).Add(10, 2, "Test"));
        Assert.IsTrue(failed.Transaction!.RolledBack);
        var lossy = new FakeConnection { ValidInstruction = false };
        Assert.ThrowsExactly<ArgumentException>(() => new StoresInstructionDataService(() => lossy).Add(10, 2, "Test"));
        Assert.HasCount(0, lossy.Commands);
        Assert.IsTrue(lossy.Transaction!.RolledBack);
    }

    [TestMethod]
    public void HistoryActionsLockCompanyStatusAndVersionAndRollbackOnFailure()
    {
        var version = new byte[8];
        var revert = new FakeConnection();
        new RejectLineDataService(new UnusedMapper(), () => revert).RequestRevert(20, 7, version, "reason", "user", 2);
        Assert.IsTrue(revert.Transaction!.Committed);
        CollectionAssert.AreEqual(new[] { "trn_LineAdjustmentCancelRequestInsert", "trn_LineAdjustmentUpdate" }, revert.Commands);
        foreach (var clause in new[] { "UPDLOCK", "HOLDLOCK", "h.CompanyId = @CompanyId", "a.StockId = @StockId", "a.Status = 0", "a.RowVersion = @RowVersion" }) StringAssert.Contains(revert.Queries.Single(), clause);
        var settle = new FakeConnection();
        new RejectLineDataService(new UnusedMapper(), () => settle).SettlePayment(20, 7, version, "user", 2);
        Assert.IsTrue(settle.Transaction!.Committed);
        CollectionAssert.AreEqual(new[] { "trn_LineAdjustmentPaymentSettle" }, settle.Commands);
        var stale = new FakeConnection { StockEligible = false };
        Assert.ThrowsExactly<InvalidOperationException>(() => new RejectLineDataService(new UnusedMapper(), () => stale).SettlePayment(20, 7, version, "user", 2));
        Assert.IsTrue(stale.Transaction!.RolledBack);
        Assert.HasCount(0, stale.Commands);
        var failure = new FakeConnection { FailCommand = "trn_LineAdjustmentUpdate" };
        Assert.ThrowsExactly<InvalidOperationException>(() => new RejectLineDataService(new UnusedMapper(), () => failure).RequestRevert(20, 7, version, "reason", "user", 2));
        Assert.IsTrue(failure.Transaction!.RolledBack);
    }

    [TestMethod]
    public void RejectCommitsAdjustmentAndStockRemovalUnderCompanyAndVersionLock()
    {
        var connection = new FakeConnection();
        new RejectLineDataService(new UnusedMapper(), () => connection).RejectLine(RejectItem(), 2);
        Assert.IsTrue(connection.Transaction!.Committed);
        var guard = connection.Queries.Single();
        foreach (var expected in new[] { "UPDLOCK", "HOLDLOCK", "h.CompanyId = @CompanyId", "p.Id = @PurchaseId", "s.RowVersion = @RowVersion", "s.Packs >= @Packs", "s.Qty >= @Qty" })
            StringAssert.Contains(guard, expected);
        var guardArguments = connection.QueryArguments.Single();
        Assert.AreEqual(2, guardArguments["CompanyId"]);
        Assert.AreEqual(30, guardArguments["PurchaseId"]);
        Assert.AreEqual(20, guardArguments["StockId"]);
        Assert.AreEqual(2m, guardArguments["Packs"]);
        Assert.AreEqual(8m, guardArguments["Qty"]);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 }, (byte[])guardArguments["RowVersion"]!);
        CollectionAssert.AreEqual(new[] { "trn_LineAdjustmentInsert", "trn_TeaStockRemove" }, connection.Commands);
        Assert.AreEqual(1, connection.Arguments[0]["adjustmentType"]);
        Assert.AreEqual(30, connection.Arguments[0]["PurchaseId"]);
        Assert.AreEqual(20, connection.Arguments[1]["stkId"]);
        Assert.AreEqual(2m, connection.Arguments[1]["stkPacks"]);
        Assert.AreEqual(8m, connection.Arguments[1]["stkQty"]);
    }

    [TestMethod]
    public void RejectRejectsChangedStockAndRollsBackOnFailure()
    {
        var stale = new FakeConnection { StockEligible = false };
        Assert.ThrowsExactly<InvalidOperationException>(() => new RejectLineDataService(new UnusedMapper(), () => stale).RejectLine(RejectItem(), 2));
        Assert.IsTrue(stale.Transaction!.RolledBack);
        Assert.HasCount(0, stale.Commands);
        var failed = new FakeConnection { FailCommand = "trn_TeaStockRemove" };
        Assert.ThrowsExactly<InvalidOperationException>(() => new RejectLineDataService(new UnusedMapper(), () => failed).RejectLine(RejectItem(), 2));
        Assert.IsTrue(failed.Transaction!.RolledBack);
        Assert.IsFalse(failed.Transaction.Committed);
        var invalid = RejectItem(); invalid.RowVersion = [1];
        var unused = new FakeConnection();
        Assert.ThrowsExactly<ArgumentException>(() => new RejectLineDataService(new UnusedMapper(), () => unused).RejectLine(invalid, 2));
        Assert.IsNull(unused.Transaction);
        invalid = RejectItem(); invalid.Qty = 0.001m;
        Assert.ThrowsExactly<ArgumentException>(() => new RejectLineDataService(new UnusedMapper(), () => unused).RejectLine(invalid, 2));
        invalid = RejectItem(); invalid.Packs = 0;
        Assert.ThrowsExactly<ArgumentException>(() => new RejectLineDataService(new UnusedMapper(), () => unused).RejectLine(invalid, 2));
    }

    [TestMethod]
    public void ShortUsesSameGuardedTransactionWithShortAdjustmentType()
    {
        var connection = new FakeConnection();
        new RejectLineDataService(new UnusedMapper(), () => connection).ShortLine(RejectItem(), 2);
        Assert.IsTrue(connection.Transaction!.Committed);
        CollectionAssert.AreEqual(new[] { "trn_LineAdjustmentInsert", "trn_TeaStockRemove" }, connection.Commands);
        Assert.AreEqual(2, connection.Arguments[0]["adjustmentType"]);
        Assert.AreEqual(2, connection.QueryArguments.Single()["CompanyId"]);
        var stale = new FakeConnection { StockEligible = false };
        Assert.ThrowsExactly<InvalidOperationException>(() => new RejectLineDataService(new UnusedMapper(), () => stale).ShortLine(RejectItem(), 2));
        Assert.IsTrue(stale.Transaction!.RolledBack);
    }

    private static RejectLineRecord RejectItem() => new() { PurchaseId = 30, StockId = 20, Packs = 2, Qty = 8, Reason = "Damaged", User = "user", RowVersion = [1, 2, 3, 4, 5, 6, 7, 8] };
    private static BlendItemRecord Item() => new() { BlendId = 10, BlendDetailId = 11, StockId = 20, StockItemId = 30, ItemName = "BOX", Packs = 2, BlendQty = 8, User = "user", RowVersion = [1, 2, 3, 4, 5, 6, 7, 8] };
    private static BlendCreationDataService Service(FakeConnection connection) => new(new UnusedMapper(), () => connection);
    private sealed class UnusedMapper : IStoredProcedureMapper
    {
        public T? QuerySingleOrDefault<T>(string procedureName, object? parameters = null) where T : class => throw new NotSupportedException();
        public IReadOnlyList<T> Query<T>(string procedureName, object? parameters = null) => throw new NotSupportedException();
        public int Execute(string procedureName, object? parameters = null) => throw new NotSupportedException();
    }

    private sealed class FakeConnection : IDbConnection
    {
        public List<string> Commands { get; } = [];
        public List<string> Queries { get; } = [];
        public List<Dictionary<string, object?>> Arguments { get; } = [];
        public List<Dictionary<string, object?>> QueryArguments { get; } = [];
        public string? FailCommand { get; init; }
        public bool DetailExists { get; init; } = true;
        public bool OwnedBlend { get; init; } = true;
        public bool InstructionExists { get; init; } = true;
        public bool ValidInstruction { get; init; } = true;
        public bool StockEligible { get; init; } = true;
        public FakeTransaction? Transaction { get; private set; }
        [AllowNull] public string ConnectionString { get; set; } = "";
        public int ConnectionTimeout => 0;
        public string Database => "test";
        public ConnectionState State { get; private set; }
        public IDbTransaction BeginTransaction() => Transaction = new FakeTransaction(this);
        public IDbTransaction BeginTransaction(IsolationLevel il) => BeginTransaction();
        public void ChangeDatabase(string databaseName) { }
        public void Close() => State = ConnectionState.Closed;
        public IDbCommand CreateCommand() => new FakeCommand(this);
        public void Open() => State = ConnectionState.Open;
        public void Dispose() => Close();
    }
    private sealed class FakeTransaction(FakeConnection connection) : IDbTransaction
    {
        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }
        public IDbConnection Connection => connection;
        public IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
        public void Commit() => Committed = true;
        public void Rollback() => RolledBack = true;
        public void Dispose() { if (!Committed) Rollback(); }
    }
    private sealed class FakeCommand(FakeConnection connection) : IDbCommand
    {
        [AllowNull] public string CommandText { get; set; } = "";
        public int CommandTimeout { get; set; }
        public CommandType CommandType { get; set; }
        public IDbConnection? Connection { get; set; } = connection;
        public IDataParameterCollection Parameters { get; } = new FakeParameters();
        public IDbTransaction? Transaction { get; set; }
        public UpdateRowSource UpdatedRowSource { get; set; }
        public void Cancel() { }
        public IDbDataParameter CreateParameter() => new FakeParameter();
        public void Dispose() { }
        public int ExecuteNonQuery()
        {
            Assert.AreSame(connection.Transaction, Transaction);
            connection.Commands.Add(CommandText);
            connection.Arguments.Add(Parameters.Cast<IDataParameter>().ToDictionary(p => p.ParameterName.TrimStart('@'), p => p.Value, StringComparer.OrdinalIgnoreCase));
            if (CommandText == connection.FailCommand) throw new InvalidOperationException("Simulated database error.");
            if (CommandText == "trn_BlendInsert") ((IDbDataParameter)Parameters["lastId"]).Value = 42;
            return 1;
        }
        public IDataReader ExecuteReader() => ExecuteReader(CommandBehavior.Default);
        public IDataReader ExecuteReader(CommandBehavior behavior)
        {
            Assert.AreSame(connection.Transaction, Transaction);
            connection.Queries.Add(CommandText);
            connection.QueryArguments.Add(Parameters.Cast<IDataParameter>().ToDictionary(p => p.ParameterName.TrimStart('@'), p => p.Value, StringComparer.OrdinalIgnoreCase));
            var table = new DataTable();
            if (CommandText.Contains("FROM documentno"))
            {
                table.Columns.Add("DocNo", typeof(int)); table.Columns.Add("DocFormat", typeof(string)); table.Columns.Add("Prefix", typeof(string)); table.Columns.Add("CompanyId", typeof(int)); table.Columns.Add("DocType", typeof(int)); table.Rows.Add(42, "0000", "B", 2, 2);
            }
            else if (CommandText.Contains("FROM dbo.blend_header")) { table.Columns.Add("Id", typeof(int)); if (connection.OwnedBlend) table.Rows.Add(10); }
            else if (CommandText.Contains("FROM dbo.storesinstructions")) { table.Columns.Add("Id", typeof(int)); if (connection.InstructionExists) table.Rows.Add(11); }
            else if (CommandText.Contains("DATALENGTH")) { table.Columns.Add("Valid", typeof(int)); table.Rows.Add(connection.ValidInstruction ? 1 : 0); }
            else if (CommandText == "trn_BlendStoresInsructionGet") { table.Columns.Add("Id", typeof(int)); table.Columns.Add("BlendId", typeof(int)); table.Columns.Add("Instruction", typeof(string)); table.Rows.Add(11, 10, "Keep dry"); }
            else if (CommandText.Contains("FROM lineadjustment a WITH")) { table.Columns.Add("Id", typeof(int)); if (connection.StockEligible) table.Rows.Add(7); }
            else if (CommandText.Contains("FROM lineadjustment a")) { table.Columns.Add("AdjustmentId", typeof(int)); table.Columns.Add("Packs", typeof(decimal)); table.Columns.Add("Qty", typeof(decimal)); table.Columns.Add("AdjustmentType", typeof(string)); table.Columns.Add("Reason", typeof(string)); table.Columns.Add("Status", typeof(string)); table.Columns.Add("StatusId", typeof(int)); table.Columns.Add("RowVersion", typeof(byte[])); table.Columns.Add("User", typeof(string)); table.Rows.Add(7, 2m, 40m, "Reject", "Damaged", "Default", 0, new byte[8], "operator"); }
            else if (CommandText.Contains("FROM teastock s")) { table.Columns.Add("Id", typeof(int)); if (connection.StockEligible) table.Rows.Add(20); }
            else if (CommandText.Contains("FROM teastock")) { table.Columns.Add("StockItemId", typeof(long)); table.Rows.Add(30L); }
            else if (CommandText.Contains("FROM blend_detail")) { table.Columns.Add("ItemName", typeof(string)); table.Columns.Add("Packs", typeof(decimal)); table.Columns.Add("Qty", typeof(decimal)); if (connection.DetailExists) table.Rows.Add("stored name", 2m, 8m); }
            else throw new InvalidOperationException("Unexpected query: " + CommandText);
            return table.CreateDataReader();
        }
        public object? ExecuteScalar() => throw new NotSupportedException();
        public void Prepare() { }
    }
    private sealed class FakeParameters : ArrayList, IDataParameterCollection
    {
        public object this[string parameterName] { get => this[IndexOf(parameterName)]!; set => this[IndexOf(parameterName)] = value; }
        public bool Contains(string parameterName) => IndexOf(parameterName) >= 0;
        public int IndexOf(string parameterName)
        {
            for (var i = 0; i < Count; i++) if (string.Equals(((IDataParameter)this[i]!).ParameterName.TrimStart('@'), parameterName.TrimStart('@'), StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
        public void RemoveAt(string parameterName) => RemoveAt(IndexOf(parameterName));
    }
    private sealed class FakeParameter : IDbDataParameter
    {
        public DbType DbType { get; set; }
        public ParameterDirection Direction { get; set; }
        public bool IsNullable => true;
        [AllowNull] public string ParameterName { get; set; } = "";
        [AllowNull] public string SourceColumn { get; set; } = "";
        public DataRowVersion SourceVersion { get; set; }
        public object? Value { get; set; }
        public byte Precision { get; set; }
        public byte Scale { get; set; }
        public int Size { get; set; }
    }
}
