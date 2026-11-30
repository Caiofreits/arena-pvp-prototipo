using NUnit.Framework;
[SetUpFixture] public class RaizDoProjeto { [OneTimeSetUp] public void Ir() { System.IO.Directory.SetCurrentDirectory(System.Environment.GetEnvironmentVariable("ARENA_ROOT") ?? System.IO.Path.GetFullPath(System.IO.Path.Combine(TestContext.CurrentContext.TestDirectory, "../../../../../.."))); } }
