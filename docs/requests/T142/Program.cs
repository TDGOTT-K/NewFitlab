using NEngine.Integration.Tests.NativeFitting.ChargeReference;

ChargeCapture.Run(Path.GetFullPath(args[0]), args.Length > 1 ? args[1] : "all");
