#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Threading.Tasks;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace MushroomSurvival
{
    public sealed class DirectSessionConnector : ISessionConnector
    {
        private readonly NetworkManager network;

        public DirectSessionConnector(NetworkManager manager)
        {
            network = manager;
            network.GetComponent<UnityTransport>().SetConnectionData("127.0.0.1", Port());
        }

        // --smoke-port <n> lets parallel test runs on one machine use different ports.
        private static ushort Port()
        {
            var arguments = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(arguments, "--smoke-port");
            return at >= 0 && at + 1 < arguments.Length && ushort.TryParse(arguments[at + 1], out var port)
                ? port : (ushort)17777;
        }

        public Task<string> CreateAsync()
        {
            if (!network.StartHost())
                throw new InvalidOperationException("Local test host failed to start.");
            return Task.FromResult("LOCAL");
        }

        public async Task JoinAsync(string code)
        {
            if (!network.StartClient())
                throw new InvalidOperationException("Local test client failed to start.");
            var deadline = Time.realtimeSinceStartup + 15f;
            while (!network.IsConnectedClient)
            {
                if (!network.IsListening || Time.realtimeSinceStartup >= deadline)
                    throw new InvalidOperationException("Local test client could not connect.");
                await Task.Delay(50);
            }
        }

        // There is no service in between: the host itself refuses a late player.
        public Task SetJoinableAsync(bool joinable) => Task.CompletedTask;

        public Task LeaveAsync()
        {
            if (network.IsListening)
                network.Shutdown();
            return Task.CompletedTask;
        }
    }
}
#endif
