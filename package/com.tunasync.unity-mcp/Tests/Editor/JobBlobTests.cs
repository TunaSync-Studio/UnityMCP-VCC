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

        [Test]
        public void TheRecordStaysWhenTheJobItselfIsTooLong()
        {
            JObject blob = Packed(Job(0, 100, JobState.Running, 300000));
            Assert.AreEqual("job-0", (string)blob["jobs"][0]["record"]["jobId"]);
        }
    }
}
