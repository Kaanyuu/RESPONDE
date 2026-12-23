using Microsoft.EntityFrameworkCore;
using Responde.Data;

namespace Responde.Tests.TestHelpers;

// Fresh empty in-memory database for each test. Never touches Supabase.
public static class TestDb
{
    public static AppDbContext Create() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);
}