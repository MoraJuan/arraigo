using Microsoft.EntityFrameworkCore;

namespace Arraigo.Infrastructure.Persistence;

public class ArraigoDbContext(DbContextOptions<ArraigoDbContext> options) : DbContext(options)
{
}