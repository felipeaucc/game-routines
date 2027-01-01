using Playnite.SDK;
using Playnite.SDK.Models;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Runtime.Remoting.Messaging;
using System.Runtime.Remoting.Proxies;

namespace GameRoutines.Tests
{
    // Exercise the SDK's actual settings path without a Playnite installation or database.
    internal sealed class TestPlaynite : IDisposable
    {
        private readonly string root = Path.Combine(Path.GetTempPath(), "GameRoutines-" + Guid.NewGuid().ToString("N"));
        public string DirectoryPath { get; }
        public string Config => Path.Combine(DirectoryPath, "config.json");
        public string Ledger => Path.Combine(DirectoryPath, "pending-notifications.json");
        public IPlayniteAPI Api { get; }
        public Dictionary<Guid, Game> Games { get; } = new Dictionary<Guid, Game>
        {
            [TestSettingsFactory.GameId] = new Game("Example") { Id = TestSettingsFactory.GameId }
        };
        public Game Game => Games[TestSettingsFactory.GameId];
        public List<Tag> Tags { get; } = new List<Tag>();
        public int Updates { get; private set; }
        public Guid? RejectUpdatesFor { get; set; }
        public ObservableCollection<NotificationMessage> Messages { get; } = new ObservableCollection<NotificationMessage>();

        public TestPlaynite(INotificationsAPI notifications = null, IDialogsFactory dialogs = null)
        {
            DirectoryPath = Directory.CreateDirectory(Path.Combine(root, "cb076ecb-ea40-4036-8094-f1c554566b49")).FullName;
            var paths = Stub<IPlaynitePathsAPI>((name, args) =>
            {
                if (name == "get_ExtensionsDataPath") return root;
                throw new NotSupportedException(name);
            });
            var games = Stub<IItemCollection<Game>>((name, args) =>
            {
                switch (name)
                {
                    case "Get": return Games.TryGetValue((Guid)args[0], out var game) ? game : null;
                    case "GetEnumerator": return Games.Values.GetEnumerator();
                    case "Update":
                        var updated = (Game)args[0];
                        if (RejectUpdatesFor == updated.Id) throw new InvalidOperationException("Test database update failed.");
                        Games[updated.Id] = updated;
                        Updates++;
                        return null;
                    default: throw new NotSupportedException(name);
                }
            });
            var tags = Stub<IItemCollection<Tag>>((name, args) =>
            {
                if (name == "GetEnumerator") return Tags.GetEnumerator();
                throw new NotSupportedException(name);
            });
            var database = Stub<IGameDatabaseAPI>((name, args) =>
            {
                switch (name)
                {
                    case "get_IsOpen": return true;
                    case "get_Games": return games;
                    case "get_Tags": return tags;
                    default: throw new NotSupportedException(name);
                }
            });
            notifications = notifications ?? Stub<INotificationsAPI>((name, args) =>
            {
                switch (name)
                {
                    case "get_Messages": return Messages;
                    case "Add": Messages.Add((NotificationMessage)args[0]); return null;
                    default: throw new NotSupportedException(name);
                }
            });
            Api = Stub<IPlayniteAPI>((name, args) =>
            {
                switch (name)
                {
                    case "get_Paths": return paths;
                    case "get_Database": return database;
                    case "get_Notifications": return notifications;
                    case "get_Dialogs": return dialogs;
                    case "AddCustomElementSupport": return null;
                    default: throw new NotSupportedException(name);
                }
            });
        }

        public void Dispose()
        {
            Directory.Delete(root, true);
        }

        public static T Stub<T>(Func<string, object[], object> handler) where T : class
        {
            return (T)new ApiProxy(typeof(T), handler).GetTransparentProxy();
        }

        private sealed class ApiProxy : RealProxy
        {
            private readonly Func<string, object[], object> handler;

            internal ApiProxy(Type type, Func<string, object[], object> handler) : base(type)
            {
                this.handler = handler;
            }

            public override IMessage Invoke(IMessage message)
            {
                var call = (IMethodCallMessage)message;
                var value = handler(call.MethodName, call.Args);
                return new ReturnMessage(value, null, 0, call.LogicalCallContext, call);
            }
        }
    }
}
