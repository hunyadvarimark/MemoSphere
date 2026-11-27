using Core.Interfaces.Repositories;
using Data.Context;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace MemoSphere.WPF.Tests
{
    [TestFixture]
    public class UnitOfWorkTests
    {
        // Az Npgsql-szolgáltató csak az első lekérdezésnél csatlakozik, a konstruktor ellenőrzéséhez
        // nincs szükség futó adatbázisra.
        private static MemoSphereDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<MemoSphereDbContext>()
                .UseNpgsql("Host=localhost;Database=unit_test;Username=test;Password=test")
                .Options;
            return new MemoSphereDbContext(options);
        }

        [Test]
        public void Constructor_InitializesEveryRepository()
        {
            using var context = CreateContext();
            var factory = new Mock<IDbContextFactory<MemoSphereDbContext>>();
            factory.Setup(f => f.CreateDbContext()).Returns(context);

            using var unitOfWork = new UnitOfWork(factory.Object);

            // Reflexióval ellenőrzi az IUnitOfWork összes repository-tulajdonságát, így egy
            // később hozzáadott, de inicializálatlanul hagyott repository is hibát jelez.
            var repositoryProperties = typeof(IUnitOfWork).GetProperties()
                .Where(p => p.PropertyType.IsGenericType &&
                            p.PropertyType.GetGenericTypeDefinition() == typeof(IGenericRepository<>))
                .ToList();

            Assert.That(repositoryProperties, Is.Not.Empty);
            foreach (var property in repositoryProperties)
            {
                Assert.That(property.GetValue(unitOfWork), Is.Not.Null,
                    $"Az IUnitOfWork.{property.Name} nincs inicializálva a UnitOfWork konstruktorában.");
            }
        }

        [Test]
        public void Constructor_NullFactory_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(() => new UnitOfWork(null!));
        }
    }
}