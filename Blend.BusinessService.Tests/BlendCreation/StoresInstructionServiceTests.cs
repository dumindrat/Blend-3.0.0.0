using Blend.BusinessService.BlendCreation;
using Blend.DataService.BlendCreation;

namespace Blend.BusinessService.Tests.BlendCreation;

[TestClass]
public sealed class StoresInstructionServiceTests
{
    [TestMethod]
    public void ValidatesScopeAndTextBeforeCallingDataService()
    {
        var data = new FakeData();
        var service = new StoresInstructionService(data);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.Get(0, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.Get((long)int.MaxValue + 1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.Get(1, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => service.Remove(1, 2, 0));
        Assert.ThrowsExactly<ArgumentException>(() => service.Add(1, 2, "  "));
        Assert.ThrowsExactly<ArgumentException>(() => service.Add(1, 2, new string('a', 201)));
        Assert.AreEqual(0, data.Calls);
        service.Add(1, 2, "  " + new string('a', 200) + "  ");
        Assert.AreEqual(new string('a', 200), data.Instruction);
        Assert.AreEqual((1, 2), data.Scope);
    }

    private sealed class FakeData : IStoresInstructionDataService
    {
        public int Calls { get; private set; }
        public string? Instruction { get; private set; }
        public (int, int) Scope { get; private set; }
        public IReadOnlyList<StoresInstructionRecord> Get(int blendId, int companyId) { Calls++; Scope = (blendId, companyId); return []; }
        public IReadOnlyList<StoresInstructionRecord> Add(int blendId, int companyId, string instruction) { Calls++; Scope = (blendId, companyId); Instruction = instruction; return []; }
        public IReadOnlyList<StoresInstructionRecord> Remove(int blendId, int companyId, int instructionId) { Calls++; Scope = (blendId, companyId); return []; }
    }
}
