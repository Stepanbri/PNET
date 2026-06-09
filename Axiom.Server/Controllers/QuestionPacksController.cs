namespace Axiom.Server.Controllers;

using Axiom.Domain.Entities;
using Axiom.Domain.Interfaces;
using Microsoft.AspNetCore.Mvc;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Collections.Generic;

// DTOs
public class QuestionPackDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public string CreatorName { get; set; } = "";
    public int RozstrelCount { get; set; }
    public int VyberCount { get; set; }
    public int StemCount { get; set; }
    public int TotalCount { get; set; }
    public List<QuestionDto> Questions { get; set; } = new();
}

public class QuestionDto
{
    public int Id { get; set; }
    public string Type { get; set; } = "";
    public string Text { get; set; } = "";
    public string ExpectedAnswer { get; set; } = "";
    public List<string> Choices { get; set; } = new();
    public int TimeLimitSeconds { get; set; }
}

public class CreatePackRequest
{
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public int CreatorId { get; set; }
}

public class AddQuestionRequest
{
    public int PackId { get; set; }
    public string Type { get; set; } = ""; // "Rozstrel", "Vyber", "Stem"
    public string Text { get; set; } = "";
    public string ExpectedAnswer { get; set; } = "";
    public List<string> Choices { get; set; } = new();
    public int TimeLimitSeconds { get; set; } = 20;
}

[ApiController]
[Route("api/[controller]")]
public class QuestionPacksController : ControllerBase
{
    private readonly IUnitOfWork _uow;

    public QuestionPacksController(IUnitOfWork uow) { _uow = uow; }

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? search, [FromQuery] string? category)
    {
        var packs = await _uow.QuestionPacks.GetAllAsync();
        var allQuestions = await _uow.Questions.GetAllAsync();
        var allUsers = await _uow.Users.GetAllAsync();
        
        var result = new List<QuestionPackDto>();
        
        foreach (var p in packs)
        {
            var questions = allQuestions.Where(q => q.QuestionPackId == p.Id).ToList();
            
            // Skip empty packs
            if (!questions.Any()) continue;
            
            // Filter by search
            if (!string.IsNullOrWhiteSpace(search) && 
                !p.Name.Contains(search, StringComparison.OrdinalIgnoreCase) &&
                !p.Category.Contains(search, StringComparison.OrdinalIgnoreCase))
                continue;
                
            // Filter by category
            if (!string.IsNullOrWhiteSpace(category) && 
                !p.Category.Equals(category, StringComparison.OrdinalIgnoreCase))
                continue;
            
            var creator = allUsers.FirstOrDefault(u => u.Id == p.CreatorId);
            
            result.Add(new QuestionPackDto
            {
                Id = p.Id,
                Name = p.Name,
                Category = p.Category,
                CreatedAt = p.CreatedAt,
                CreatorName = creator?.Username ?? "Neznámý",
                RozstrelCount = questions.Count(q => q.Type == Axiom.Domain.Enums.QuestionType.Rozstrel),
                VyberCount = questions.Count(q => q.Type == Axiom.Domain.Enums.QuestionType.Vyber),
                StemCount = questions.Count(q => q.Type == Axiom.Domain.Enums.QuestionType.STEM),
                TotalCount = questions.Count
            });
        }
        
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetById(int id)
    {
        var pack = await _uow.QuestionPacks.GetByIdAsync(id);
        if (pack == null) return NotFound();
        
        var allQuestions = await _uow.Questions.GetAllAsync();
        var questions = allQuestions.Where(q => q.QuestionPackId == id).ToList();
        var allUsers = await _uow.Users.GetAllAsync();
        var creator = allUsers.FirstOrDefault(u => u.Id == pack.CreatorId);

        var dto = new QuestionPackDto
        {
            Id = pack.Id,
            Name = pack.Name,
            Category = pack.Category,
            CreatedAt = pack.CreatedAt,
            CreatorName = creator?.Username ?? "Neznámý",
            RozstrelCount = questions.Count(q => q.Type == Axiom.Domain.Enums.QuestionType.Rozstrel),
            VyberCount = questions.Count(q => q.Type == Axiom.Domain.Enums.QuestionType.Vyber),
            StemCount = questions.Count(q => q.Type == Axiom.Domain.Enums.QuestionType.STEM),
            TotalCount = questions.Count,
            Questions = questions.Select(q => new QuestionDto
            {
                Id = q.Id,
                Type = q.Type.ToString(),
                Text = q.Text,
                ExpectedAnswer = q.ExpectedAnswer,
                Choices = JsonSerializer.Deserialize<List<string>>(q.ChoicesJson) ?? new(),
                TimeLimitSeconds = q.TimeLimitSeconds
            }).ToList()
        };

        return Ok(dto);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePackRequest req)
    {
        var pack = new QuestionPack
        {
            Name = req.Name,
            Category = req.Category,
            CreatorId = req.CreatorId
        };
        
        await _uow.QuestionPacks.AddAsync(pack);
        await _uow.CommitAsync();
        return Ok(new { pack.Id });
    }

    [HttpPost("{packId}/questions")]
    public async Task<IActionResult> AddQuestion(int packId, [FromBody] AddQuestionRequest req)
    {
        var pack = await _uow.QuestionPacks.GetByIdAsync(packId);
        if (pack == null) return NotFound();

        if (!Enum.TryParse<Axiom.Domain.Enums.QuestionType>(req.Type, true, out var qType))
            return BadRequest("Neznámý typ otázky.");

        var question = new Question
        {
            QuestionPackId = packId,
            Type = qType,
            Text = req.Text,
            ExpectedAnswer = req.ExpectedAnswer,
            ChoicesJson = JsonSerializer.Serialize(req.Choices),
            TimeLimitSeconds = Math.Clamp(req.TimeLimitSeconds, 4, 60)
        };
        
        await _uow.Questions.AddAsync(question);
        await _uow.CommitAsync();
        return Ok(new { question.Id });
    }
    
    [HttpDelete("{packId}/questions/{questionId}")]
    public async Task<IActionResult> RemoveQuestion(int packId, int questionId)
    {
        var q = await _uow.Questions.GetByIdAsync(questionId);
        if (q == null || q.QuestionPackId != packId) return NotFound();
        
        _uow.Questions.Remove(q);
        await _uow.CommitAsync();
        return Ok();
    }
}
