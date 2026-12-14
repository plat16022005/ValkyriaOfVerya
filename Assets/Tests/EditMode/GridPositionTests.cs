using NUnit.Framework;

namespace Valkyria.Tests.EditMode
{
    public class GridPositionTests
    {
        [Test]
        public void IsValid_Checks3x3FormationBounds()
        {
            Assert.IsTrue(new GridPosition(0, 0).IsValid());
            Assert.IsTrue(new GridPosition(2, 2).IsValid());
            Assert.IsFalse(new GridPosition(-1, 0).IsValid());
            Assert.IsFalse(new GridPosition(3, 1).IsValid());
            Assert.IsFalse(new GridPosition(1, 3).IsValid());
        }

        [Test]
        public void ManhattanDistanceAndAdjacency_WorkCorrectly()
        {
            var center = new GridPosition(1, 1);
            var front = new GridPosition(0, 1);
            var corner = new GridPosition(0, 0);

            Assert.AreEqual(1, center.ManhattanDistance(front));
            Assert.IsTrue(center.IsAdjacent(front));
            Assert.AreEqual(2, center.ManhattanDistance(corner));
            Assert.IsFalse(center.IsAdjacent(corner));
        }

        [Test]
        public void RowColumnAndEquality_CompareCoordinatesAccurately()
        {
            var a = new GridPosition(2, 1);
            var b = new GridPosition(2, 2);
            var c = new GridPosition(2, 1);

            Assert.IsTrue(a.IsSameRow(b));
            Assert.IsFalse(a.IsSameColumn(b));
            Assert.IsTrue(a == c);
            Assert.IsFalse(a == b);
        }
    }
}
