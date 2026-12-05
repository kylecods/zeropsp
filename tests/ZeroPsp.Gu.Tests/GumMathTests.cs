using System;
using System.Runtime.InteropServices;

using FluentAssertions;

using Xunit;

using ZeroPsp.Gu;
using ZeroPsp.Gum;

namespace ZeroPsp.Gu.Tests
{
    public sealed class GumMathTests
    {
        #region Public Methods

        [Fact]
        public void GumMatrixStack_PushPopOverflowUnderflowAndUploadToGu_BehaveExactly()
        {
            GumMatrixStack stack = new();
            stack.Depth.Should().Be(1);
            stack.CurrentMatrix.Should().Be(PspMatrix4x4.Identity);

            stack.Translate(2.0f, 3.0f, -4.0f);
            stack.PushMatrix();
            stack.Depth.Should().Be(2);
            stack.Scale(2.0f, 2.0f, 2.0f);
            stack.CurrentMatrix.M00.Should().Be(2.0f);
            stack.CurrentMatrix.M03.Should().Be(2.0f);

            stack.PopMatrix();
            stack.Depth.Should().Be(1);
            stack.CurrentMatrix.M00.Should().Be(1.0f);
            stack.CurrentMatrix.M03.Should().Be(2.0f);

            Action underflow = () => stack.PopMatrix();
            underflow.Should().Throw<InvalidOperationException>()
                .WithMessage("GumMatrixStack underflow: cannot pop the base matrix.");

            for (int i = 1; i < GumMatrixStack.MaxDepth; i++)
            {
                stack.PushMatrix();
            }

            stack.Depth.Should().Be(32);

            Action overflow = () => stack.PushMatrix();
            overflow.Should().Throw<InvalidOperationException>()
                .WithMessage("GumMatrixStack overflow: maximum depth of 32 exceeded.");

            unsafe
            {
                uint* list = (uint*)NativeMemory.AlignedAlloc(64 * sizeof(uint), 16);

                try
                {
                    GuContext gu = new();
                    gu.Start(GuContextType.Send, list, 64);
                    stack.UploadTo(gu, GuMatrixMode.World);
                    int words = gu.EndList();

                    words.Should().Be(16);
                    list[0].Should().Be(GePacket.Pack(GeCommand.WorldMatrixNumber, 0u));
                    list[10].Should().Be(GePacket.PackFloat(GeCommand.WorldMatrixData, 2.0f));
                    list[11].Should().Be(GePacket.PackFloat(GeCommand.WorldMatrixData, 3.0f));
                    list[12].Should().Be(GePacket.PackFloat(GeCommand.WorldMatrixData, -4.0f));
                }
                finally
                {
                    NativeMemory.AlignedFree(list);
                }
            }
        }

        [Fact]
        public void MatrixAndVector_ExactOperationsMatchColumnMajorMath()
        {
            PspVector3 a = new(1.0f, 0.0f, 0.0f);
            PspVector3 b = new(0.0f, 1.0f, 0.0f);
            PspVector3.Cross(a, b).Should().Be(PspVector3.UnitZ);
            PspVector3.Dot(a, b).Should().Be(0.0f);
            PspVector3.Normalize(new PspVector3(0.0f, 3.0f, 4.0f)).Should().Be(new PspVector3(0.0f, 0.6f, 0.8f));

            PspMatrix4x4 trans = PspMatrix4x4.CreateTranslation(10.0f, -5.0f, 2.0f);
            PspMatrix4x4 scale = PspMatrix4x4.CreateScale(2.0f, 3.0f, 4.0f);
            PspMatrix4x4 combined = trans * scale;

            PspVector4 point = new(1.0f, 2.0f, 3.0f, 1.0f);
            PspVector4 transformed = PspMatrix4x4.Transform(in combined, point);
            transformed.Should().Be(new PspVector4(12.0f, 1.0f, 14.0f, 1.0f));

            PspMatrix4x4 lookAt = PspMatrix4x4.CreateLookAt(new PspVector3(0.0f, 0.0f, 5.0f), PspVector3.Zero, PspVector3.UnitY);
            PspVector4 eyeOrigin = PspMatrix4x4.Transform(in lookAt, new PspVector4(0.0f, 0.0f, 5.0f, 1.0f));
            eyeOrigin.Should().Be(new PspVector4(0.0f, 0.0f, 0.0f, 1.0f));

            PspVector4 targetView = PspMatrix4x4.Transform(in lookAt, new PspVector4(0.0f, 0.0f, 0.0f, 1.0f));
            targetView.Should().Be(new PspVector4(0.0f, 0.0f, -5.0f, 1.0f));

            PspMatrix4x4 ortho = PspMatrix4x4.CreateOrthographic(0.0f, 480.0f, 272.0f, 0.0f, -1.0f, 1.0f);
            PspVector4 topLeft = PspMatrix4x4.Transform(in ortho, new PspVector4(0.0f, 0.0f, 0.0f, 1.0f));
            topLeft.Should().Be(new PspVector4(-1.0f, 1.0f, 0.0f, 1.0f));
        }

        #endregion
    }
}
