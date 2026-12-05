using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

using FluentAssertions;

using Xunit;

namespace ZeroPsp.Sys.Tests
{
    public sealed class NidAndStructLayoutTests
    {
        #region Public Methods

        [Fact]
        public void AllPspImports_MatchExactSha1LittleEndianNidAndHaveNoDuplicates()
        {
            Assembly sysAssembly = typeof(LoadExecForUser).Assembly;
            int totalImports = 0;

            foreach (Type type in sysAssembly.GetTypes())
            {
                PspLibraryAttribute? libraryAttr = type.GetCustomAttribute<PspLibraryAttribute>();

                if (libraryAttr is null)
                {
                    continue;
                }

                HashSet<uint> nidsInLibrary = [];
                MethodInfo[] methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);

                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo method = methods[i];
                    PspImportAttribute? importAttr = method.GetCustomAttribute<PspImportAttribute>();

                    if (importAttr is null)
                    {
                        continue;
                    }

                    string symbolName = string.IsNullOrWhiteSpace(importAttr.EntryPoint)
                        ? method.Name
                        : importAttr.EntryPoint;

                    byte[] hash = SHA1.HashData(Encoding.ASCII.GetBytes(symbolName));
                    uint expectedNid = BinaryPrimitives.ReadUInt32LittleEndian(hash.AsSpan(0, 4));

                    importAttr.Nid.Should().Be(expectedNid, $"symbol '{symbolName}' in library '{libraryAttr.Name}' must match its SHA-1 NID");
                    nidsInLibrary.Add(importAttr.Nid).Should().BeTrue($"duplicate NID 0x{importAttr.Nid:X8} in '{libraryAttr.Name}'");
                    totalImports++;
                }
            }

            totalImports.Should().Be(73);
        }

        [Fact]
        public unsafe void NativeStructs_MatchExactAbiSizesAndFieldOffsets()
        {
            sizeof(SceCtrlData).Should().Be(16);
            Marshal.OffsetOf<SceCtrlData>(nameof(SceCtrlData.TimeStamp)).Should().Be((nint)0);
            Marshal.OffsetOf<SceCtrlData>(nameof(SceCtrlData.Buttons)).Should().Be((nint)4);
            Marshal.OffsetOf<SceCtrlData>(nameof(SceCtrlData.Lx)).Should().Be((nint)8);
            Marshal.OffsetOf<SceCtrlData>(nameof(SceCtrlData.Ly)).Should().Be((nint)9);
            Marshal.OffsetOf<SceCtrlData>(nameof(SceCtrlData.Reserved)).Should().Be((nint)10);

            sizeof(ScePspDateTime).Should().Be(16);
            Marshal.OffsetOf<ScePspDateTime>(nameof(ScePspDateTime.Year)).Should().Be((nint)0);
            Marshal.OffsetOf<ScePspDateTime>(nameof(ScePspDateTime.Month)).Should().Be((nint)2);
            Marshal.OffsetOf<ScePspDateTime>(nameof(ScePspDateTime.Day)).Should().Be((nint)4);
            Marshal.OffsetOf<ScePspDateTime>(nameof(ScePspDateTime.Hour)).Should().Be((nint)6);
            Marshal.OffsetOf<ScePspDateTime>(nameof(ScePspDateTime.Minute)).Should().Be((nint)8);
            Marshal.OffsetOf<ScePspDateTime>(nameof(ScePspDateTime.Second)).Should().Be((nint)10);
            Marshal.OffsetOf<ScePspDateTime>(nameof(ScePspDateTime.Microsecond)).Should().Be((nint)12);

            sizeof(SceIoStat).Should().Be(88);
            Marshal.OffsetOf<SceIoStat>(nameof(SceIoStat.Mode)).Should().Be((nint)0);
            Marshal.OffsetOf<SceIoStat>(nameof(SceIoStat.Attributes)).Should().Be((nint)4);
            Marshal.OffsetOf<SceIoStat>(nameof(SceIoStat.Size)).Should().Be((nint)8);
            Marshal.OffsetOf<SceIoStat>(nameof(SceIoStat.CreationTime)).Should().Be((nint)16);
            Marshal.OffsetOf<SceIoStat>(nameof(SceIoStat.AccessTime)).Should().Be((nint)32);
            Marshal.OffsetOf<SceIoStat>(nameof(SceIoStat.ModificationTime)).Should().Be((nint)48);
            Marshal.OffsetOf<SceIoStat>(nameof(SceIoStat.Private)).Should().Be((nint)64);

            sizeof(PspUtilityDialogCommon).Should().Be(48);
            Marshal.OffsetOf<PspUtilityDialogCommon>(nameof(PspUtilityDialogCommon.Size)).Should().Be((nint)0);
            Marshal.OffsetOf<PspUtilityDialogCommon>(nameof(PspUtilityDialogCommon.Result)).Should().Be((nint)28);
            Marshal.OffsetOf<PspUtilityDialogCommon>(nameof(PspUtilityDialogCommon.Reserved)).Should().Be((nint)32);

            sizeof(PspUtilityMsgDialogParams).Should().Be(580);
            Marshal.OffsetOf<PspUtilityMsgDialogParams>(nameof(PspUtilityMsgDialogParams.Base)).Should().Be((nint)0);
            Marshal.OffsetOf<PspUtilityMsgDialogParams>(nameof(PspUtilityMsgDialogParams.Unknown)).Should().Be((nint)48);
            Marshal.OffsetOf<PspUtilityMsgDialogParams>(nameof(PspUtilityMsgDialogParams.Mode)).Should().Be((nint)52);
            Marshal.OffsetOf<PspUtilityMsgDialogParams>(nameof(PspUtilityMsgDialogParams.ErrorValue)).Should().Be((nint)56);
            Marshal.OffsetOf<PspUtilityMsgDialogParams>(nameof(PspUtilityMsgDialogParams.Message)).Should().Be((nint)60);
            Marshal.OffsetOf<PspUtilityMsgDialogParams>(nameof(PspUtilityMsgDialogParams.Options)).Should().Be((nint)572);
            Marshal.OffsetOf<PspUtilityMsgDialogParams>(nameof(PspUtilityMsgDialogParams.ButtonPressed)).Should().Be((nint)576);

            sizeof(PspGeCallbackData).Should().Be(4 * sizeof(nint));
            Marshal.OffsetOf<PspGeCallbackData>(nameof(PspGeCallbackData.SignalFunc)).Should().Be((nint)0);
            Marshal.OffsetOf<PspGeCallbackData>(nameof(PspGeCallbackData.SignalArg)).Should().Be((nint)sizeof(nint));
            Marshal.OffsetOf<PspGeCallbackData>(nameof(PspGeCallbackData.FinishFunc)).Should().Be((nint)(2 * sizeof(nint)));
            Marshal.OffsetOf<PspGeCallbackData>(nameof(PspGeCallbackData.FinishArg)).Should().Be((nint)(3 * sizeof(nint)));

            sizeof(PspGeListArgs).Should().Be(4 * sizeof(nint));
            Marshal.OffsetOf<PspGeListArgs>(nameof(PspGeListArgs.Size)).Should().Be((nint)0);
            Marshal.OffsetOf<PspGeListArgs>(nameof(PspGeListArgs.Context)).Should().Be((nint)sizeof(nint));
            Marshal.OffsetOf<PspGeListArgs>(nameof(PspGeListArgs.NumStacks)).Should().Be((nint)(2 * sizeof(nint)));
            Marshal.OffsetOf<PspGeListArgs>(nameof(PspGeListArgs.Stacks)).Should().Be((nint)(3 * sizeof(nint)));
        }

        #endregion
    }
}
