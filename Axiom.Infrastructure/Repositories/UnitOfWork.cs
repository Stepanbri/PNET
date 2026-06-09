namespace Axiom.Infrastructure.Repositories;

using Axiom.Domain.Entities;
using Axiom.Domain.Interfaces;
using Axiom.Infrastructure.Data;
using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

public class UnitOfWork : IUnitOfWork
{
    private readonly AppDbContext _context;
    private readonly ILogger<UnitOfWork> _logger;

    public IRepository<User> Users { get; private set; }
    public IRepository<QuestionPack> QuestionPacks { get; private set; }
    public IRepository<Question> Questions { get; private set; }

    public UnitOfWork(AppDbContext context, ILogger<UnitOfWork> logger)
    {
        _context = context;
        _logger = logger;
        
        Users = new Repository<User>(_context);
        QuestionPacks = new Repository<QuestionPack>(_context);
        Questions = new Repository<Question>(_context);
    }

    public async Task<int> CommitAsync()
    {
        _logger.LogInformation("Committing changes to database");
        try 
        {
            return await _context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error while saving changes to database");
            throw;
        }
    }

    public void Dispose()
    {
        _logger.LogDebug("Disposing UnitOfWork and DbContext");
        _context.Dispose();
        GC.SuppressFinalize(this);
    }
}
