using Blend.DataService.BlendCreation;
using Blend.DataService.Mapping;
using Blend.DataService.RejectLines;

namespace Blend.DataService.Tests.RejectLines;

[TestClass]
public sealed class RejectLineDataServiceTests
{
    [TestMethod]
    public void SearchPassesCompanyAndActualProcedureParameters()
    {
        var mapper = new RecordingMapper();
        var service = new RejectLineDataService(mapper, () => throw new InvalidOperationException());
        var rows = service.GetStraightLines("all", 2);
        Assert.AreSame(mapper.Rows, rows);
        Assert.AreEqual("trn_StraightLineSearchForAdjustments", mapper.Procedure);
        Assert.AreEqual("", mapper.Parameters!.GetType().GetProperty("searchstr")!.GetValue(mapper.Parameters));
        Assert.AreEqual(2, mapper.Parameters.GetType().GetProperty("CompanyId")!.GetValue(mapper.Parameters));
        service.GetStraightLines("BOX", 3);
        Assert.AreEqual("BOX", mapper.Parameters!.GetType().GetProperty("searchstr")!.GetValue(mapper.Parameters));
        Assert.AreEqual(3, mapper.Parameters.GetType().GetProperty("CompanyId")!.GetValue(mapper.Parameters));
        Assert.ThrowsExactly<ArgumentException>(() => service.GetStraightLines(new string('x', 11), 3));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.GetStraightLines("", 0));
        var error = new InvalidOperationException("database error"); mapper.Failure = error;
        Assert.AreSame(error, Assert.ThrowsExactly<InvalidOperationException>(() => service.GetStraightLines("", 3)));
    }

    private sealed class RecordingMapper : IStoredProcedureMapper
    {
        public IReadOnlyList<StraightLineStockRecord> Rows { get; } = [new() { Id = 1 }];
        public string? Procedure { get; private set; }
        public object? Parameters { get; private set; }
        public Exception? Failure { get; set; }
        public IReadOnlyList<T> Query<T>(string procedureName, object? parameters = null)
        {
            if (Failure is not null) throw Failure;
            Procedure = procedureName; Parameters = parameters;
            return (IReadOnlyList<T>)(object)Rows;
        }
        public T? QuerySingleOrDefault<T>(string procedureName, object? parameters = null) where T : class => throw new NotSupportedException();
        public int Execute(string procedureName, object? parameters = null) => throw new NotSupportedException();
    }
}
