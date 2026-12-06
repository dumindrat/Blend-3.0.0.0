using System;
using System.Collections.Generic;
using Blend.DataService.BlendCreation;

namespace Blend.BusinessService.BlendCreation;

public interface IStoresInstructionService
{
    IReadOnlyList<StoresInstructionRecord> Get(long blendId, int companyId);
    IReadOnlyList<StoresInstructionRecord> Add(long blendId, int companyId, string instruction);
    IReadOnlyList<StoresInstructionRecord> Remove(long blendId, int companyId, int instructionId);
}

public sealed class StoresInstructionService(IStoresInstructionDataService data) : IStoresInstructionService
{
    public IReadOnlyList<StoresInstructionRecord> Get(long blendId, int companyId) => data.Get(Validate(blendId, companyId), companyId);

    public IReadOnlyList<StoresInstructionRecord> Add(long blendId, int companyId, string instruction)
    {
        var id = Validate(blendId, companyId);
        if (string.IsNullOrWhiteSpace(instruction)) throw new ArgumentException("Enter an instruction.", nameof(instruction));
        instruction = instruction.Trim();
        if (instruction.Length > 200) throw new ArgumentException("Instructions cannot exceed 200 characters.", nameof(instruction));
        return data.Add(id, companyId, instruction);
    }

    public IReadOnlyList<StoresInstructionRecord> Remove(long blendId, int companyId, int instructionId)
    {
        var id = Validate(blendId, companyId);
        if (instructionId <= 0) throw new ArgumentOutOfRangeException(nameof(instructionId));
        return data.Remove(id, companyId, instructionId);
    }

    private static int Validate(long blendId, int companyId)
    {
        if (blendId <= 0 || blendId > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(blendId));
        if (companyId <= 0) throw new ArgumentOutOfRangeException(nameof(companyId));
        return (int)blendId;
    }
}
