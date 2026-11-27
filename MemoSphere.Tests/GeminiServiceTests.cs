using System.Net;
using System.Text;
using System.Text.Json;
using Core.Enums;

namespace MemoSphere.WPF.Tests
{
    [TestFixture]
    public class GeminiServiceTests
    {
        private const string ApiKey = "test-api-key";

        // 1 ms várakozással épül fel a szolgáltatás, hogy az újrapróbálkozásos tesztek ne tartsanak másodpercekig.
        private static GeminiService CreateService(StubHttpMessageHandler handler) =>
            new GeminiService(ApiKey, new HttpClient(handler), initialDelayMilliseconds: 1);

        // ---------- Segédfüggvények a Gemini-válasz felépítéséhez ----------

        private static HttpResponseMessage Ok(string text, string finishReason = "STOP")
        {
            var body = JsonSerializer.Serialize(new
            {
                candidates = new[]
                {
                    new { content = new { parts = new[] { new { text } } }, finishReason }
                }
            });

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }

        private static HttpResponseMessage Status(HttpStatusCode code) =>
            new HttpResponseMessage(code) { Content = new StringContent("{}") };

        private static string QuestionsJson(int count, int wrongAnswersPerQuestion = 3) =>
            JsonSerializer.Serialize(Enumerable.Range(1, count).Select(i => new
            {
                Question = $"Kérdés {i}?",
                Answer = $"Válasz {i}",
                WrongAnswers = Enumerable.Range(1, wrongAnswersPerQuestion)
                                         .Select(w => $"Rossz válasz {i}.{w}")
                                         .ToList()
            }));

        // ---------- Kérdésgenerálás ----------

        [Test]
        public async Task GenerateQuestionsAsync_ValidJson_ReturnsParsedPairs()
        {
            var handler = new StubHttpMessageHandler(() => Ok(QuestionsJson(3)));
            var service = CreateService(handler);

            var result = await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.MultipleChoice);

            Assert.That(result, Has.Count.EqualTo(3));
            Assert.That(result[0].Question, Is.EqualTo("Kérdés 1?"));
            Assert.That(result[0].Answer, Is.EqualTo("Válasz 1"));
            Assert.That(result[0].WrongAnswers, Has.Count.EqualTo(3));
            Assert.That(handler.Requests, Has.Count.EqualTo(1));
        }

        [Test]
        public async Task GenerateQuestionsAsync_InvalidJson_ReturnsEmptyList()
        {
            var handler = new StubHttpMessageHandler(() => Ok("ez nem érvényes JSON"));
            var service = CreateService(handler);

            var result = await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.ShortAnswer);

            Assert.That(result, Is.Empty);
        }

        [Test]
        public async Task GenerateQuestionsAsync_MultipleChoiceWithTooFewWrongAnswers_FiltersThemOut()
        {
            var json = JsonSerializer.Serialize(new[]
            {
                new { Question = "Jó kérdés?", Answer = "A", WrongAnswers = new[] { "B", "C", "D" } },
                new { Question = "Rossz kérdés?", Answer = "A", WrongAnswers = new[] { "B" } }
            });
            var service = CreateService(new StubHttpMessageHandler(() => Ok(json)));

            var result = await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.MultipleChoice);

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(result[0].Question, Is.EqualTo("Jó kérdés?"));
        }

        [Test]
        public async Task GenerateQuestionsAsync_MoreThanThreeItems_ReturnsOnlyThree()
        {
            var service = CreateService(new StubHttpMessageHandler(() => Ok(QuestionsJson(5))));

            var result = await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.TrueFalse);

            Assert.That(result, Has.Count.EqualTo(3));
        }

        [Test]
        public async Task GenerateQuestionsAsync_SafetyFilter_ReturnsEmptyList()
        {
            var service = CreateService(new StubHttpMessageHandler(() => Ok(string.Empty, finishReason: "SAFETY")));

            var result = await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.MultipleChoice);

            Assert.That(result, Is.Empty);
        }

        // ---------- Hibakezelés és újrapróbálkozás ----------

        [Test]
        public async Task GenerateQuestionsAsync_RateLimitThenSuccess_RetriesAndReturnsResult()
        {
            var handler = new StubHttpMessageHandler(
                () => Status(HttpStatusCode.TooManyRequests),
                () => Ok(QuestionsJson(1)));
            var service = CreateService(handler);

            var result = await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.MultipleChoice);

            Assert.That(result, Has.Count.EqualTo(1));
            Assert.That(handler.Requests, Has.Count.EqualTo(2), "Egy sikertelen és egy sikeres kérést vártam.");
        }

        [Test]
        public void GenerateQuestionsAsync_Unauthorized_DoesNotRetry()
        {
            var handler = new StubHttpMessageHandler(() => Status(HttpStatusCode.Unauthorized));
            var service = CreateService(handler);

            Assert.ThrowsAsync<HttpRequestException>(async () =>
                await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.MultipleChoice));

            Assert.That(handler.Requests, Has.Count.EqualTo(1), "Rossz API-kulcsnál nincs értelme újrapróbálkozni.");
        }

        [Test]
        public void GenerateQuestionsAsync_ServerAlwaysUnavailable_ThrowsAfterAllRetries()
        {
            var handler = new StubHttpMessageHandler(() => Status(HttpStatusCode.ServiceUnavailable));
            var service = CreateService(handler);

            var ex = Assert.ThrowsAsync<Exception>(async () =>
                await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.MultipleChoice));

            Assert.That(ex!.Message, Does.Contain("nem elérhető"));
            Assert.That(handler.Requests, Has.Count.EqualTo(4), "1 első kérés + 3 újrapróbálkozás.");
        }

        // ---------- A kérés felépítése ----------

        [Test]
        public async Task Request_SendsApiKeyInHeader_AndRequestsJsonMode()
        {
            var handler = new StubHttpMessageHandler(() => Ok(QuestionsJson(1)));
            var service = CreateService(handler);

            await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.MultipleChoice);

            var request = handler.Requests.Single();
            Assert.That(request.ApiKey, Is.EqualTo(ApiKey));
            Assert.That(request.Uri!.ToString(), Does.Not.Contain(ApiKey), "A kulcs nem kerülhet az URL-be.");
            Assert.That(request.Body, Does.Contain("\"responseMimeType\":\"application/json\""));
        }

        // ---------- Válasz értékelése ----------

        [Test]
        public async Task EvaluateAnswerAsync_ValidJson_ReturnsVerdictAndExplanation()
        {
            var json = "{\"is_correct\": true, \"explanation\": \"Helyes válasz.\"}";
            var service = CreateService(new StubHttpMessageHandler(() => Ok(json)));

            var (isCorrect, explanation) = await service.EvaluateAnswerAsync("Kérdés?", "Felhasználói válasz", "Etalon válasz");

            Assert.That(isCorrect, Is.True);
            Assert.That(explanation, Is.EqualTo("Helyes válasz."));
        }

        [Test]
        public async Task EvaluateAnswerAsync_EmptyResponse_ReturnsFalse()
        {
            var service = CreateService(new StubHttpMessageHandler(() => Ok(string.Empty)));

            var (isCorrect, explanation) = await service.EvaluateAnswerAsync("Kérdés?", "Válasz", "Etalon");

            Assert.That(isCorrect, Is.False);
            Assert.That(explanation, Is.EqualTo("Az AI üres választ küldött."));
        }

        [Test]
        public async Task EvaluateAnswerAsync_NetworkFailure_ReturnsFalseInsteadOfThrowing()
        {
            var handler = new StubHttpMessageHandler(() => throw new HttpRequestException("hálózati hiba"));
            var service = CreateService(handler);

            var (isCorrect, explanation) = await service.EvaluateAnswerAsync("Kérdés?", "Válasz", "Etalon");

            Assert.That(isCorrect, Is.False);
            Assert.That(explanation, Is.EqualTo("Technikai hiba történt az értékelés során."));
        }
        [Test]
        public async Task GenerateQuestionsAsync_QuestionCountParameter_ControlsPromptAndResultSize()
        {
            var handler = new StubHttpMessageHandler(() => Ok(QuestionsJson(8)));
            var service = CreateService(handler);

            var result = await service.GenerateQuestionsAsync(
                "Jegyzet szövege", QuestionType.MultipleChoice, questionCount: 5);

            Assert.That(result, Has.Count.EqualTo(5));
            Assert.That(handler.Requests.Single().Body, Does.Contain("pontosan 5 darab"));
        }

        [Test]
        public async Task GenerateQuestionsAsync_ExistingQuestions_AreIncludedInPrompt()
        {
            var handler = new StubHttpMessageHandler(() => Ok(QuestionsJson(3)));
            var service = CreateService(handler);

            await service.GenerateQuestionsAsync(
                "Jegyzet szövege", QuestionType.TrueFalse,
                existingQuestions: new[] { "Mi a holtpont fogalma?" });

            Assert.That(handler.Requests.Single().Body, Does.Contain("Mi a holtpont fogalma?"));
            Assert.That(handler.Requests.Single().Body, Does.Contain("Már meglévő kérdések"));
        }

        [Test]
        public async Task GenerateQuestionsAsync_PromptContainsGroundingRules()
        {
            var handler = new StubHttpMessageHandler(() => Ok(QuestionsJson(3)));
            var service = CreateService(handler);

            await service.GenerateQuestionsAsync("Jegyzet szövege", QuestionType.ShortAnswer);

            Assert.That(handler.Requests.Single().Body, Does.Contain("Csak a szövegben szereplő információra építs"));
        }
    }
}