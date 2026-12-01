using System.Runtime.InteropServices;
using PlayStationHub.Application.Abstractions;

namespace PlayStationHub.Infrastructure.Security;

/// <summary>
/// Stores secrets in the Secret Service (GNOME Keyring, KWallet…) through libsecret, loaded at run time so the
/// hub still starts where it is missing. Uses libsecret's non-variadic API (…v_sync), which .NET can call.
/// </summary>
internal sealed class LibSecretStore : ISecretStore, IDisposable
{
    private const string SchemaName = "br.dev.playstationhub.Secret";
    private const string ApplicationAttribute = "application";
    private const string KeyAttribute = "key";
    private const string ApplicationName = "playstation-hub";

    // SecretSchema: name, flags, SecretSchemaAttribute[32] {name, type}, reserved int, 7 reserved pointers.
    private static readonly int SchemaSize = (2 * IntPtr.Size) + (32 * 2 * IntPtr.Size) + IntPtr.Size + (7 * IntPtr.Size);

    private readonly Lock _gate = new();
    private readonly Native _native;
    private readonly IntPtr _schema;
    private readonly List<IntPtr> _schemaStrings = [];

    private LibSecretStore(Native native)
    {
        _native = native;
        _schema = Marshal.AllocHGlobal(SchemaSize);
        for (var offset = 0; offset < SchemaSize; offset += IntPtr.Size)
        {
            Marshal.WriteIntPtr(_schema, offset, IntPtr.Zero);
        }

        Marshal.WriteIntPtr(_schema, 0, SchemaString(SchemaName));
        WriteAttribute(0, ApplicationAttribute);
        WriteAttribute(1, KeyAttribute);
    }

    public SecretStoreKind Kind => SecretStoreKind.OperatingSystemVault;

    public string Description => "Cofre do sistema (Secret Service)";

    /// <summary>Returns null and the reason when libsecret or a Secret Service is not available.</summary>
    public static LibSecretStore? TryCreate(out string? unavailableReason)
    {
        if (!OperatingSystem.IsLinux())
        {
            unavailableReason = "o cofre do sistema só é suportado no Linux nesta versão";
            return null;
        }

        if (!Native.TryLoad(out var native, out unavailableReason))
        {
            return null;
        }

        var store = new LibSecretStore(native!);
        try
        {
            // A lookup of a key that does not exist proves a Secret Service is reachable without prompting.
            store.Lookup("__availability-probe__");
            return store;
        }
        catch (SecretStoreException exception)
        {
            unavailableReason = exception.Message;
            store.Dispose();
            return null;
        }
    }

    public Task<string?> GetAsync(string key, CancellationToken cancellationToken) =>
        Task.Run(() => Lookup(key), cancellationToken);

    public Task SetAsync(string key, string secret, CancellationToken cancellationToken) =>
        Task.Run(() => Store(key, secret), cancellationToken);

    public Task DeleteAsync(string key, CancellationToken cancellationToken) =>
        Task.Run(() => Clear(key), cancellationToken);

    public void Dispose()
    {
        foreach (var pointer in _schemaStrings)
        {
            Marshal.FreeCoTaskMem(pointer);
        }

        Marshal.FreeHGlobal(_schema);
    }

    private string? Lookup(string key) => WithAttributes(key, (attributes, error) =>
    {
        var result = _native.LookupV(_schema, attributes, IntPtr.Zero, error);
        ThrowOnError(error, "ler");
        if (result == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            return Marshal.PtrToStringUTF8(result);
        }
        finally
        {
            _native.PasswordFree(result);
        }
    });

    private void Store(string key, string secret) => WithAttributes<object?>(key, (attributes, error) =>
    {
        var label = Utf8($"PlayStation Hub: {key}");
        var value = Utf8(secret);
        try
        {
            _native.StoreV(_schema, attributes, IntPtr.Zero, label, value, IntPtr.Zero, error);
            ThrowOnError(error, "gravar");
            return null;
        }
        finally
        {
            Marshal.FreeCoTaskMem(label);
            ZeroAndFree(value, secret);
        }
    });

    private void Clear(string key) => WithAttributes<object?>(key, (attributes, error) =>
    {
        _native.ClearV(_schema, attributes, IntPtr.Zero, error);
        ThrowOnError(error, "apagar");
        return null;
    });

    private T WithAttributes<T>(string key, Func<IntPtr, IntPtr, T> call)
    {
        lock (_gate)
        {
            var table = _native.HashTableNew(_native.StrHash, _native.StrEqual);
            var strings = new[] { Utf8(ApplicationAttribute), Utf8(ApplicationName), Utf8(KeyAttribute), Utf8(key) };
            var error = Marshal.AllocHGlobal(IntPtr.Size);
            Marshal.WriteIntPtr(error, IntPtr.Zero);
            try
            {
                _native.HashTableInsert(table, strings[0], strings[1]);
                _native.HashTableInsert(table, strings[2], strings[3]);
                return call(table, error);
            }
            finally
            {
                _native.HashTableUnref(table);
                foreach (var pointer in strings)
                {
                    Marshal.FreeCoTaskMem(pointer);
                }

                Marshal.FreeHGlobal(error);
            }
        }
    }

    private void ThrowOnError(IntPtr errorSlot, string action)
    {
        var error = Marshal.ReadIntPtr(errorSlot);
        if (error == IntPtr.Zero)
        {
            return;
        }

        // GError: GQuark domain (uint32), gint code, gchar* message.
        var message = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(error, 8)) ?? "erro desconhecido";
        _native.ErrorFree(error);
        Marshal.WriteIntPtr(errorSlot, IntPtr.Zero);
        throw new SecretStoreException($"Não foi possível {action} no cofre do sistema: {message}");
    }

    private void WriteAttribute(int index, string name)
    {
        var offset = (2 * IntPtr.Size) + (index * 2 * IntPtr.Size);
        Marshal.WriteIntPtr(_schema, offset, SchemaString(name));
        Marshal.WriteInt32(_schema, offset + IntPtr.Size, 0); // SECRET_SCHEMA_ATTRIBUTE_STRING
    }

    /// <summary>Strings referenced by the schema live as long as the store.</summary>
    private IntPtr SchemaString(string value)
    {
        var pointer = Marshal.StringToCoTaskMemUTF8(value);
        _schemaStrings.Add(pointer);
        return pointer;
    }

    /// <summary>Per-call strings; the caller frees them.</summary>
    private static IntPtr Utf8(string value) => Marshal.StringToCoTaskMemUTF8(value);

    private static void ZeroAndFree(IntPtr pointer, string secret)
    {
        // Do not leave the plaintext in freed native memory.
        var length = System.Text.Encoding.UTF8.GetByteCount(secret);
        for (var i = 0; i < length; i++)
        {
            Marshal.WriteByte(pointer, i, 0);
        }

        Marshal.FreeCoTaskMem(pointer);
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int StoreVDelegate(IntPtr schema, IntPtr attributes, IntPtr collection, IntPtr label, IntPtr password, IntPtr cancellable, IntPtr error);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr LookupVDelegate(IntPtr schema, IntPtr attributes, IntPtr cancellable, IntPtr error);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ClearVDelegate(IntPtr schema, IntPtr attributes, IntPtr cancellable, IntPtr error);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void PointerDelegate(IntPtr pointer);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr HashTableNewDelegate(IntPtr hash, IntPtr equal);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int HashTableInsertDelegate(IntPtr table, IntPtr key, IntPtr value);

    private sealed class Native
    {
        public required StoreVDelegate StoreV { get; init; }

        public required LookupVDelegate LookupV { get; init; }

        public required ClearVDelegate ClearV { get; init; }

        public required PointerDelegate PasswordFree { get; init; }

        public required PointerDelegate ErrorFree { get; init; }

        public required HashTableNewDelegate HashTableNew { get; init; }

        public required HashTableInsertDelegate HashTableInsert { get; init; }

        public required PointerDelegate HashTableUnref { get; init; }

        public required IntPtr StrHash { get; init; }

        public required IntPtr StrEqual { get; init; }

        public static bool TryLoad(out Native? native, out string? reason)
        {
            native = null;
            if (!NativeLibrary.TryLoad("libsecret-1.so.0", out var secret))
            {
                reason = "a biblioteca libsecret não está instalada";
                return false;
            }

            if (!NativeLibrary.TryLoad("libglib-2.0.so.0", out var glib))
            {
                reason = "a biblioteca GLib não está instalada";
                return false;
            }

            try
            {
                native = new Native
                {
                    StoreV = Function<StoreVDelegate>(secret, "secret_password_storev_sync"),
                    LookupV = Function<LookupVDelegate>(secret, "secret_password_lookupv_sync"),
                    ClearV = Function<ClearVDelegate>(secret, "secret_password_clearv_sync"),
                    PasswordFree = Function<PointerDelegate>(secret, "secret_password_free"),
                    ErrorFree = Function<PointerDelegate>(glib, "g_error_free"),
                    HashTableNew = Function<HashTableNewDelegate>(glib, "g_hash_table_new"),
                    HashTableInsert = Function<HashTableInsertDelegate>(glib, "g_hash_table_insert"),
                    HashTableUnref = Function<PointerDelegate>(glib, "g_hash_table_unref"),
                    StrHash = NativeLibrary.GetExport(glib, "g_str_hash"),
                    StrEqual = NativeLibrary.GetExport(glib, "g_str_equal"),
                };
                reason = null;
                return true;
            }
            catch (EntryPointNotFoundException exception)
            {
                reason = $"a versão instalada da libsecret não tem a função {exception.Message}";
                return false;
            }
        }

        private static T Function<T>(IntPtr library, string name)
            where T : Delegate =>
            Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(library, name));
    }
}

internal sealed class SecretStoreException : Exception
{
    public SecretStoreException()
    {
    }

    public SecretStoreException(string message)
        : base(message)
    {
    }

    public SecretStoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
