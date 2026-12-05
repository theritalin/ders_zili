using System;
using System.Collections.Generic;
using OkulZili.Core;
using Xunit;

namespace OkulZili.Tests
{
    public class ScheduleShiftTests
    {
        static BellEntry B(int h, int m, bool on = true)
        {
            return new BellEntry(new TimeSpan(h, m, 0), BellType.Ogretmen, "") { Enabled = on };
        }

        [Fact]
        public void ForwardShiftsOnlyLater()
        {
            var edited = B(11, 0); var before = B(9, 0); var same = B(10, 55); var after = B(11, 30); var off = B(12, 0, false);
            var l = new List<BellEntry> { before, same, edited, after, off };
            Assert.Equal(2, ScheduleShift.CountAfter(l, edited, new TimeSpan(10, 55, 0)));
            Assert.Equal(2, ScheduleShift.ShiftLater(l, edited, new TimeSpan(10, 55, 0), TimeSpan.FromMinutes(5)));
            Assert.Equal(new TimeSpan(9, 0, 0), before.Time);
            Assert.Equal(new TimeSpan(10, 55, 0), same.Time);
            Assert.Equal(new TimeSpan(11, 0, 0), edited.Time);
            Assert.Equal(new TimeSpan(11, 35, 0), after.Time);
            Assert.Equal(new TimeSpan(12, 5, 0), off.Time);
        }

        [Fact]
        public void BackwardShift()
        {
            var edited = B(10, 50); var after = B(11, 30);
            Assert.Equal(1, ScheduleShift.ShiftLater(new[] { edited, after }, edited, new TimeSpan(10, 55, 0), TimeSpan.FromMinutes(-5)));
            Assert.Equal(new TimeSpan(11, 25, 0), after.Time);
        }

        [Fact]
        public void OverflowChangesNothing()
        {
            var edited = B(10, 0); var a = B(11, 0); var b = B(23, 58);
            Assert.Equal(-1, ScheduleShift.ShiftLater(new[] { edited, a, b }, edited, new TimeSpan(9, 55, 0), TimeSpan.FromMinutes(5)));
            Assert.Equal(new TimeSpan(11, 0, 0), a.Time);
            Assert.Equal(new TimeSpan(23, 58, 0), b.Time);
        }

        [Fact]
        public void UnderflowChangesNothing()
        {
            var edited = B(0, 1); var a = B(0, 3); var b = B(5, 0);
            Assert.Equal(-1, ScheduleShift.ShiftLater(new[] { edited, a, b }, edited, new TimeSpan(0, 0, 0), TimeSpan.FromMinutes(-5)));
            Assert.Equal(new TimeSpan(0, 3, 0), a.Time);
        }

        [Fact]
        public void NoneAfterReturnsZero()
        {
            var edited = B(15, 0); var a = B(9, 0);
            Assert.Equal(0, ScheduleShift.ShiftLater(new[] { edited, a }, edited, new TimeSpan(14, 55, 0), TimeSpan.FromMinutes(5)));
            Assert.Equal(0, ScheduleShift.CountAfter(new[] { edited, a }, edited, new TimeSpan(14, 55, 0)));
        }
    }
}
