namespace Axiom.GameEngine.Core;

using System;
using System.Collections.Generic;
using Axiom.Domain.GameObjects;

public interface IQuestionService
{
    ActiveQuestion GetRandomRozstrelQuestion();
    ActiveQuestion GetRandomChoiceQuestion();
}

public class MockQuestionService : IQuestionService
{
    private readonly Random _rnd = new();

    public ActiveQuestion GetRandomRozstrelQuestion()
    {
        var pool = new[]
        {
            new { Q = "Kolik barev má česká vlajka?", A = "3" },
            new { Q = "V jakém roce byla založena Univerzita Karlova?", A = "1348" },
            new { Q = "Kolik krajů má ČR?", A = "14" },
            new { Q = "Kolik centimetrů měří Sněžka?", A = "160330" },
            new { Q = "V jakém roce skončila Druhá světová válka?", A = "1945" }
        };
        var q = pool[_rnd.Next(pool.Length)];
        
        return new ActiveQuestion
        {
            QuestionType = "Numeric",
            QuestionText = q.Q,
            CorrectAnswer = q.A,
            TimeLimitSeconds = 15
        };
    }

    public ActiveQuestion GetRandomChoiceQuestion()
    {
        var pool = new[]
        {
            new { Q = "Které město je hlavním městem ČR?", Options = new[]{"Brno", "Plzeň", "Praha", "Ostrava"}, A = "Praha" },
            new { Q = "Která řeka protéká Prahou?", Options = new[]{"Labe", "Vltava", "Morava", "Odra"}, A = "Vltava" },
            new { Q = "Jaká je nejvyšší hora ČR?", Options = new[]{"Praděd", "Sněžka", "Klínovec", "Lysá hora"}, A = "Sněžka" }
        };
        var q = pool[_rnd.Next(pool.Length)];
        
        return new ActiveQuestion
        {
            QuestionType = "Choice",
            QuestionText = q.Q,
            Options = new List<string>(q.Options),
            CorrectAnswer = q.A,
            TimeLimitSeconds = 15
        };
    }
}
