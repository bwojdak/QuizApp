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
    private const int DefaultTimeLimitSeconds = 20;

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
        var quizExists = await _context.Quizzes.AnyAsync(q => q.Id == quizId);
        if (!quizExists) return NotFound();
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

        GeneratedQuizDto? generated;
        try
        {
            generated = JsonSerializer.Deserialize<GeneratedQuizDto>(text,
                new JsonSerializerOptions(JsonSerializerDefaults.Web));
        }
        catch (JsonException)
        {
            return StatusCode(StatusCodes.Status502BadGateway, "AI returned an invalid response.");
        }

        var validQuestions = generated?.Questions
            .Where(IsValidGeneratedQuestion)
            .ToList() ?? [];

        if (validQuestions.Count == 0)
            return StatusCode(StatusCodes.Status502BadGateway, "AI did not return any valid questions.");

        int maxOrder = await _context.Questions
            .Where(q => q.QuizId == quizId)
            .MaxAsync(q => (int?)q.OrderInQuiz) ?? 0;

        var questions = validQuestions.Select((q, index) =>
        {
            var answers = q.Answers.ToArray();
            Random.Shared.Shuffle(answers);

            return new Question
            {
                QuizId = quizId,
                Content = q.Content,
                OrderInQuiz = maxOrder + 1 + index,
                TimeLimitSeconds = DefaultTimeLimitSeconds,
                Answers = answers.Select(a => new Answer
                {
                    Content = a.Content,
                    IsCorrect = a.IsCorrect
                }).ToList()
            };
        }).ToList();

        _context.Questions.AddRange(questions);
        await _context.SaveChangesAsync();

        var result = questions.Select(q => new QuestionDto(
            q.Id,
            q.Content,
            q.TimeLimitSeconds,
            q.OrderInQuiz,
            q.Answers.Select(a => new AnswerDto(a.Id, a.Content, a.IsCorrect)).ToList()
        )).ToList();

        return Ok(result);
    }

    private static bool IsValidGeneratedQuestion(GeneratedQuestionDto q) =>
        !string.IsNullOrWhiteSpace(q.Content)
        && q.Content.Length <= 300
        && q.Answers.Count == 4
        && q.Answers.Count(a => a.IsCorrect) == 1
        && q.Answers.All(a => !string.IsNullOrWhiteSpace(a.Content) && a.Content.Length <= 200);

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