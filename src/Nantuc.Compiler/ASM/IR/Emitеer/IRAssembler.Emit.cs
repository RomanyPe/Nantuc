using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.Asm.IR.Emitеer;

public partial class IRAssembler
{
	// ============================================================
	// Второй проход: эмиссия байтов. Offset пересчитывается той же
	// Align/AdvanceInstructionOffset-логикой, что и в проходе 1.
	//
	// ВНИМАНИЕ: padding имеет размер 7 - рассчитан на alignment ≤ 8
	// (все текущие вызовы EmitData используют 1 или 8).
	// ============================================================
	private ulong EmitItem(BinaryWriter writer, AsmItem item, ulong offset,
					   Dictionary<string, ulong> labelAddresses)
	{
		return item switch
		{
			AsmLabel => offset,
			AsmInstruction instr => EmitInstructionItem(writer, instr, offset, labelAddresses),
			AsmData data => EmitDataItem(writer, data, offset, labelAddresses),
			_ => offset,
		};
	}

	private ulong EmitInstructionItem(BinaryWriter writer, AsmInstruction instr, ulong offset,
									  Dictionary<string, ulong> labelAddresses)
	{
		writer.Write(InstructionEncoder.Encode(
		instr.OpCode.ToUint(),
		(uint)instr.FirstReg,
		(uint)instr.SecondReg,
		(uint)instr.Size));
		offset += 4;

		if (!instr.HasImmediate && !instr.IsJump)
			return offset;

		offset = PadTo(writer, offset, 8);

		ulong data = instr.IsJump
			? ResolveJumpTarget(instr, labelAddresses)
			: instr.Immediate!.Value;

		writer.Write(data);
		return offset + 8;
	}

	private ulong ResolveJumpTarget(AsmInstruction instr, Dictionary<string, ulong> labelAddresses)
	{
		if (!labelAddresses.TryGetValue(instr.TargetLabel!, out var targetAddr))
			ErrorReporter.Throw(ErrorCode.Asm_UndefinedLabel, instr.SourceSpan,
				DiagnosticData.Of(instr.TargetLabel!),
				DiagnosticData.Of("unknown (IR mode)")); 
		return targetAddr;
	}

	private ulong EmitDataItem(BinaryWriter writer, AsmData data, ulong offset,
						   Dictionary<string, ulong> labelAddresses)
	{
		offset = PadTo(writer, offset, (ulong)data.Alignment);

		byte[] bytes = data.Data;
		if (data.Relocations is { Count: > 0 })
		{
			bytes = (byte[])data.Data.Clone();
			foreach (var rel in data.Relocations)
			{
				if (!labelAddresses.TryGetValue(rel.Label, out ulong addr))
					ErrorReporter.Throw(ErrorCode.Asm_UndefinedLabel, data.SourceSpan,
						DiagnosticData.Of(rel.Label), DiagnosticData.Of(rel.Offset));
				BitConverter.GetBytes(addr).CopyTo(bytes, rel.Offset);
			}
		}

		writer.Write(bytes);
		return offset + (ulong)bytes.Length;
	}

	private static ulong PadTo(BinaryWriter writer, ulong offset, ulong alignment)
	{
		const int PaddingChunkSize = 64;

		ulong aligned = Align(offset, alignment);
		int pad = (int)(aligned - offset);
		if (pad <= 0)
			return aligned;

		Span<byte> zeros = stackalloc byte[PaddingChunkSize];
		while (pad > 0)
		{
			int chunk = Math.Min(pad, PaddingChunkSize);
			writer.Write(zeros[..chunk]);
			pad -= chunk;
		}

		return aligned;
	}
}
