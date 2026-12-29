using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace TunaSync.UnityMCP.Editor.Tests
{
    // What stays of finished jobs over a script reload, when it is more than fits.
    public sealed class JobBlobTests
    {
        private static JobManager.PersistedJob Job(int n, int chars, string state = JobState.Completed, int code = 0)
        {
            return new JobManager.PersistedJob
            {
                Record = new JobRecord
                {
                    JobId = "job-" + n,
                    Method = "eval.run",
                    State = state,
                    StartedAt = "2026-01-01T00:00:" + (99 - n) + "Z", // the order of starting is not that of ending
                    UpdatedAt = "2026-01-01T01:00:" + n.ToString("00") + "Z",
                    Result = new string('x', chars),
                },
                Params = code > 0 ? new JObject { ["code"] = new string('c', code) } : null,
            };
        }

        private static JObject Packed(params JobManager.PersistedJob[] jobs)
        {
            JobManager.PersistedBlob blob = new JobManager.PersistedBlob();
            blob.Jobs.AddRange(jobs);
            string json = JobManager.Pack(blob);
            Assert.LessOrEqual(json.Length, JobManager.MaxBlobChars);
            return JObject.Parse(json);
        }

        private static string[] WithResult(JObject blob)
        {
            return blob["jobs"].Select(j => j["record"]).Where(r => r["result"] is JValue)
                .Select(r => (string)r["jobId"]).OrderBy(id => id).ToArray();
        }

        [Test]
        public void HugeExceptionKeepsOtherResultsAndTheEndOfTheError()
        {
            JobManager.PersistedJob failed = Job(2, 0, JobState.Failed);
            failed.Record.Result = null;
            string message = "Problem " + new string('x', 300000) + " Check before retrying.";
            failed.Record.Error = ErrorObj.Make(ErrorCodes.EvalRuntimeError, message, true);
            JobRecord live = failed.Record;
            JObject blob = Packed(Job(0, 42), Job(1, 42), failed);
            CollectionAssert.AreEqual(new[] { "job-0", "job-1" }, WithResult(blob));
            JToken error = blob["jobs"][2]["record"]["error"];
            Assert.AreEqual(ErrorCodes.EvalRuntimeError, (string)error["code"]);
            Assert.IsTrue((bool)error["retryable"]);
            StringAssert.StartsWith("Problem ", (string)error["message"]);
            StringAssert.Contains("truncated", (string)error["message"]);
            StringAssert.EndsWith("Check before retrying.", (string)error["message"]);
            Assert.AreEqual(message, live.Error.Message);
        }

        [Test]
        public void TheNewestResultsStay()
        {
            JObject blob = Packed(Enumerable.Range(0, 10).Select(n => Job(n, n == 1 ? 50 : 60000)).ToArray());
            CollectionAssert.AreEqual(new[] { "job-1", "job-6", "job-7", "job-8", "job-9" }, WithResult(blob));
            Assert.AreEqual(10, blob["jobs"].Count(), "every job still says how it ended");
            StringAssert.Contains("too long to keep", (string)blob["jobs"][0]["record"]["result"]["dropped"]);
        }

        [Test]
        public void AnOlderOneThatStillFitsStaysToo()
        {
            CollectionAssert.AreEqual(new[] { "job-0", "job-2" },
                WithResult(Packed(Job(0, 60000), Job(1, 200000), Job(2, 100000))));
        }

        [Test]
        public void NothingIsDroppedBeforeItHasTo()
        {
            CollectionAssert.AreEqual(new[] { "job-0", "job-1" }, WithResult(Packed(Job(0, 120000), Job(1, 120000))));
        }

        [TestCase(null, true)]
        [TestCase("gate", true)]
        [TestCase("compile", true)]
        [TestCase(EvalService.Running, false)]
        public void OnlyASnippetThatHasNotBegunGoesOnAfterAReload(string phase, bool goesOn)
        {
            Assert.AreEqual(goesOn, new EvalJobExecutor().CanResume(new JobRecord { Phase = phase }));
        }

        [TestCase(null)]
        [TestCase("gate")]
        [TestCase("compile")]
        public void CancelClosesEveryResumableEvalBeforeTheNextMainThreadTurn(string phase)
        {
            JobRecord record = Job(0, 0, JobState.Running).Record;
            record.Phase = phase;
            Assert.IsTrue(new EvalJobExecutor().CanResume(record));
            Assert.IsTrue(JobManager.CanCancelBeforeStart(record));
            Assert.AreEqual(ErrorCodes.Cancelled, JobManager.CancelNow(record).Code);
            Assert.IsNull(record.Message);
            record.Phase = EvalService.Running;
            Assert.IsFalse(JobManager.CanCancelBeforeStart(record));
            record.Method = "vrc.upload";
            record.Phase = "compile";
            Assert.IsFalse(JobManager.CanCancelBeforeStart(record));
            Assert.IsNull(JobManager.CancelNow(record));
        }

        [Test]
        public void CancellingAnExecutingEvalKeepsTheWarningInItsRecord()
        {
            const string warning =
                "Cancelled while its code was running. Code that waits goes on by itself and can still change the project. " +
                "Look at the project before you run it again.";
            JobManager.PersistedJob job = Job(0, 0, JobState.Running);
            JobRecord record = job.Record;
            record.Phase = EvalService.Running;
            record.Message = "executing";
            ErrorObj error = JobManager.CancelNow(record);
            Assert.AreEqual(ErrorCodes.Cancelled, error.Code);
            Assert.IsFalse(record.CancelledDuringEval);
            record.State = JobState.Cancelled;
            Assert.IsTrue(record.CancelledDuringEval);
            Assert.AreEqual(warning, (string)Packed(job)["jobs"][0]["record"]["message"]);
        }

        [Test]
        public void TheRecordStaysWhenTheJobItselfIsTooLong()
        {
            JObject blob = Packed(Job(0, 100, JobState.Running, 300000));
            Assert.AreEqual("job-0", (string)blob["jobs"][0]["record"]["jobId"]);
        }
    }
}
