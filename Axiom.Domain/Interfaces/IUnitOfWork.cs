namespace Axiom.Domain.Interfaces;

using Axiom.Domain.Entities;
using System;
using System.Threading.Tasks;

public interface IUnitOfWork : IDisposable
{
    IRepository<User> Users { get; }
    IRepository<QuestionPack> QuestionPacks { get; }
    IRepository<Question> Questions { get; }
    
    Task<int> CommitAsync();
}
