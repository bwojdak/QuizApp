using System.Text.Json;
using Anthropic;
using Anthropic.Models.Messages;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Quiz.Api.Data;
using Quiz.Api.DTOs;
using Quiz.Api.Models;


namespace Quiz.Api.Controllers;

[ApiController]
[Route("api/quizzes")]
public class QuestionsController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly AnthropicClient _anthropic;

    public QuestionsController(AppDbContext context, AnthropicClient anthropic)
    {
        _anthropic = anthropic;
        _context = context;
    }

    [HttpPost("{quizId:int}/questions")]
    public async Task<IActionResult> CreateQuestion([FromRoute] int quizId,
        [FromBody] QuestionCreateDto questionCreateDto)
    {
        var quizExists = await _context.Quizzes.AnyAsync(q => q.Id == quizId);
        if (!quizExists) return NotFound();

        int maxOrder = await _context.Questions
            .Where(q => q.QuizId == quizId)
            .MaxAsync(q => (int?)q.OrderInQuiz) ?? 0;

        int orderInQuiz = maxOrder + 1;

        var question = new Question
        {
            QuizId = quizId,
            Content = questionCreateDto.Content,
            OrderInQuiz = orderInQuiz,
            TimeLimitSeconds = questionCreateDto.TimeLimitSeconds,
            Answers = questionCreateDto.Answers.Select(a => new Answer
            {
                Content = a.Content,
                IsCorrect = a.IsCorrect
            }).ToList()
        };
        _context.Questions.Add(question);
        await _context.SaveChangesAsync();

        var result = new QuestionDto
        (
            question.Id,
            question.Content,
            question.TimeLimitSeconds,
            question.OrderInQuiz,
            question.Answers.Select(a => new AnswerDto(a.Id, a.Content, a.IsCorrect)).ToList()
        );
        return CreatedAtAction(nameof(GetQuestion), new { quizId, questionId = question.Id }, result);
    }

    [HttpPost("{quizId:int}/questions/generate")]
    public async Task<IActionResult> GenerateQuestion([FromRoute] int quizId, GenerateQuestionsRequestDto dto)
    {
        var quiz = await _context.Quizzes.FirstOrDefaultAsync(q => q.Id == quizId);
        if (quiz is null) return NotFound();
        var prompt = $"""
                      Generate {dto.QuestionsCount} quiz questions about: {dto.Topic}.
                      Difficulty: {dto.difficulty}.
                      Each question must have exactly 4 answers, and exactly one of them must be correct.
                      Write the questions and answers in English, These questions will be used in a live multiplayer quiz game, so keep them short and readable on a phone screen.
                      """;
        var response = await _anthropic.Messages.Create(new MessageCreateParams
        {
            Model = "claude-opus-5-5",
            MaxTokens = 16000,
            Messages = [new UserMessageParam { Content = prompt }],
            OutputConfig = new OutputConfig
            {
                Format = new JsonOutputFormat
                {
                    Schema = new Dictionary<string, JsonElement>
                    {
                        ["type"] = JsonSerializer.SerializeToElement("object"),
                        ["properties"] = JsonSerializer.SerializeToElement(new
                        {
                            questions = new // GeneratedQuiz.Questions
                            {
                                type = "array",
                                items = new // GeneratedQuestion
                                {
                                    type = "object",
                                    properties = new
                                    {
                                        content = new { type = "string" },
                                        answers = new // GeneratedQuestion.Answers
                                        {
                                            type = "array",
                                            items = new // GeneratedAnswerDto
                                            {
                                                type = "object",
                                                properties = new
                                                {
                                                    content = new { type = "string" },
                                                    isCorrect = new { type = "boolean" }
                                                },
                                                required = new[] { "content", "isCorrect" },
                                                additionalProperties = false
                                            }
                                        }
                                    },
                                    required = new[] { "content", "answers" },
                                    additionalProperties = false
                                }
                            }
                        }),
                        ["required"] = JsonSerializer.SerializeToElement(new[] { "questions" }),
                        ["additionalProperties"] = JsonSerializer.SerializeToElement(false),
                    }
                }
            },
        });

        var text = string.Join("", response.Content
            .Select(b => b.Value)
            .OfType<TextBlock>()
            .Select(t => t.Text));

        var generated = JsonSerializer.Deserialize<GeneratedQuizDto>(text,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));

        return Ok(generated);
    }

    [HttpGet("{quizId:int}/questions/{questionId:int}")]
    public async Task<IActionResult> GetQuestion([FromRoute] int quizId, [FromRoute] int questionId)
    {
        var result = await _context.Questions
            .Where(q => q.QuizId == quizId && q.Id == questionId)
            .Select(q => new QuestionDto
            (
                q.Id,
                q.Content,
                q.TimeLimitSeconds,
                q.OrderInQuiz,
                q.Answers
                    .OrderBy(a => a.Id)
                    .Select(a => new
                        AnswerDto(
                            a.Id,
                            a.Content,
                            a.IsCorrect
                        ))
                    .ToList()
            ))
            .FirstOrDefaultAsync();

        if (result is null)
            return NotFound();

        return Ok(result);
    }

    [HttpDelete("{quizId:int}/questions/{questionId:int}")]
    public async Task<IActionResult> DeleteQuestion([FromRoute] int quizId, [FromRoute] int questionId)
    {
        var question = await _context.Questions
            .Where(q => q.QuizId == quizId && q.Id == questionId)
            .FirstOrDefaultAsync();
        if (question is null) return NotFound();
        _context.Questions.Remove(question);
        await _context.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("{quizId:int}/questions/{questionId:int}")]
    public async Task<IActionResult> UpdateQuestion([FromRoute] int questionId, [FromRoute] int quizId,
        [FromBody] QuestionCreateDto dto)
    {
        var question = await _context.Questions.Include(q => q.Answers)
            .Where(q => q.QuizId == quizId && q.Id == questionId)
            .FirstOrDefaultAsync();
        if (question is null) return NotFound();
        question.TimeLimitSeconds = dto.TimeLimitSeconds;
        question.Content = dto.Content;
        _context.Answers.RemoveRange(question.Answers);
        question.Answers = dto.Answers.Select(a => new Answer
        {
            Content = a.Content,
            IsCorrect = a.IsCorrect
        }).ToList();
        await _context.SaveChangesAsync();
        return NoContent();
    }
}