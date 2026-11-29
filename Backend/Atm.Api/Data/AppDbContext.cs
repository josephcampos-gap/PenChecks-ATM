using Microsoft.EntityFrameworkCore;

namespace Atm.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
}
