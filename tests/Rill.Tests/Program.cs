if (args is ["chaos-serve", var served]) ChaosTests.Serve(served);
else if (args is ["chaos-departures", var departing]) Environment.ExitCode = ChaosTests.Departures(departing);
else if (args is ["chaos", var spec, var seconds, var seed, .. var rest])
    Environment.ExitCode = ChaosTests.Run(spec, int.Parse(seconds), int.Parse(seed), rest is [var clients] ? int.Parse(clients) : 8);
else if (args is ["--inspect-worker"]) WorkerStall.Run(inspect: true);
else if (args is ["async"]) AsyncTests.Run();
else if (args is ["ws-models"]) WebSocketModelTests.Run();
else if (args is ["output"]) OutputTests.Run();
else if (args is ["ws-apps"]) WebSocketAppTests.Run();
else Tests.Run();
