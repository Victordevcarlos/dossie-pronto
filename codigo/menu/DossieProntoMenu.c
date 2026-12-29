// "Comprimir PDF" no primeiro menu do botão direito do Windows 11: um servidor COM pequeno (IExplorerCommand) que o
// Explorer carrega pelo pacote DossieProntoMenu.msix. Adaptado do FileeExplorerMenu.c do Filee (MIT, LICENCA-FILEE.txt).
// Sem runtime de C. Só olha os nomes dos arquivos escolhidos e abre o Dossie Pronto.exe, que está ao lado desta DLL.

#define WIN32_LEAN_AND_MEAN
#define COBJMACROS
#define CINTERFACE
#include <windows.h>
#include <shobjidl.h>
#include <shlobj.h>
#include <shlwapi.h>

// {9CB37987-1311-4794-AEC5-500D2E58A2AB}: igual ao do AppxManifest.xml.
static const CLSID kClsidCommand = {0x9cb37987, 0x1311, 0x4794, {0xae, 0xc5, 0x50, 0x0d, 0x2e, 0x58, 0xa2, 0xab}};
// Local copies of the interface and folder ids, so the DLL does not need libuuid.
static const IID kIidUnknown = {0x00000000, 0x0000, 0x0000, {0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46}};
static const IID kIidClassFactory = {0x00000001, 0x0000, 0x0000, {0xc0, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x46}};
static const IID kIidExplorerCommand = {0xa08ce4d0, 0xfa25, 0x44ab, {0xb5, 0x7c, 0xc7, 0xb1, 0xc3, 0x23, 0xe0, 0xb9}};


#define TITLE_PDF L"Comprimir PDF"
#define TITLE_OTHER L"Transformar em PDF comprimido"
#define APP_EXE L"Dossie Pronto.exe"
// CreateProcess aceita 32767 caracteres. Seleção maior abre o programa mais de uma vez: a fila dele junta tudo numa janela.
#define MAX_COMMAND_LINE 30000

// Igual a Motor.Convertidos (Motor.cs), mais o PDF.
static const WCHAR *const kExtensions[] = {L".pdf", L".jpg", L".jpeg", L".png", L".heic", L".heif", L".webp", L".tif", L".tiff", L".bmp",
    L".doc", L".docx", L".odt", L".rtf", L".txt", L".xls", L".xlsx", L".ods", L".ppt", L".pptx"};

static HMODULE g_module;
static volatile LONG g_locks; // live objects + class factory references + LockServer calls

static BOOL SameGuid(const GUID *a, const GUID *b)
{
    const BYTE *x = (const BYTE *)a;
    const BYTE *y = (const BYTE *)b;
    for (int i = 0; i < (int)sizeof(GUID); i++)
    {
        if (x[i] != y[i])
            return FALSE;
    }
    return TRUE;
}

// ---- Small helpers (no CRT) ------------------------------------------------------------------------------------

/// Growable UTF-16 buffer on the process heap.
typedef struct Text
{
    WCHAR *data;
    SIZE_T length;
    SIZE_T capacity;
    BOOL failed;
} Text;

static void TextAppendN(Text *text, const WCHAR *value, SIZE_T count)
{
    if (text->failed)
        return;
    if (text->length + count + 1 > text->capacity)
    {
        SIZE_T capacity = text->capacity ? text->capacity : 1024;
        while (text->length + count + 1 > capacity)
            capacity *= 2;
        WCHAR *grown = text->data
                           ? (WCHAR *)HeapReAlloc(GetProcessHeap(), 0, text->data, capacity * sizeof(WCHAR))
                           : (WCHAR *)HeapAlloc(GetProcessHeap(), 0, capacity * sizeof(WCHAR));
        if (!grown)
        {
            text->failed = TRUE;
            return;
        }
        text->data = grown;
        text->capacity = capacity;
    }
    for (SIZE_T i = 0; i < count; i++)
        text->data[text->length + i] = value[i];
    text->length += count;
    text->data[text->length] = 0;
}

static void TextAppend(Text *text, const WCHAR *value)
{
    TextAppendN(text, value, (SIZE_T)lstrlenW(value));
}

static void TextFree(Text *text)
{
    if (text->data)
        HeapFree(GetProcessHeap(), 0, text->data);
    text->data = NULL;
    text->length = text->capacity = 0;
}

/// Full path of a file next to this DLL (the install folder, i.e. the package's external location).
static BOOL PathNextToModule(const WCHAR *name, WCHAR *buffer, DWORD size)
{
    DWORD length = GetModuleFileNameW(g_module, buffer, size);
    if (length == 0 || length >= size)
        return FALSE;
    while (length > 0 && buffer[length - 1] != L'\\')
        length--;
    if (length == 0 || length + (DWORD)lstrlenW(name) >= size)
        return FALSE;
    lstrcpyW(buffer + length, name);
    return TRUE;
}

/// 0: algum arquivo não serve. 1: todos são PDF. 2: há outros tipos que viram PDF.
static int KindOf(IShellItemArray *items)
{
    DWORD count = 0;
    if (!items || FAILED(IShellItemArray_GetCount(items, &count)) || count == 0)
        return 0;
    int kind = 1;
    for (DWORD i = 0; i < count; i++)
    {
        IShellItem *item = NULL;
        LPWSTR path = NULL;
        BOOL known = FALSE;
        if (FAILED(IShellItemArray_GetItemAt(items, i, &item)))
            return 0;
        if (SUCCEEDED(IShellItem_GetDisplayName(item, SIGDN_FILESYSPATH, &path)) && path)
        {
            const WCHAR *extension = PathFindExtensionW(path);
            for (int e = 0; e < (int)ARRAYSIZE(kExtensions) && !known; e++)
            {
                if (lstrcmpiW(extension, kExtensions[e]) == 0)
                {
                    known = TRUE;
                    if (e > 0)
                        kind = 2;
                }
            }
            CoTaskMemFree(path);
        }
        IShellItem_Release(item);
        if (!known)
            return 0;
    }
    return kind;
}

// PROC_THREAD_ATTRIBUTE_DESKTOP_APP_POLICY e PROCESS_CREATION_DESKTOP_APP_BREAKAWAY_DISABLE_PROCESS_TREE.
#define ATTRIBUTE_APP_POLICY 0x20012
#define KEEP_IN_PACKAGE 0x02

/// Starts the program with the given command line and returns without waiting for it.
static HRESULT StartApp(const WCHAR *exe, WCHAR *commandLine)
{
    WCHAR folder[1024];
    lstrcpynW(folder, exe, ARRAYSIZE(folder));
    for (int i = lstrlenW(folder) - 1; i >= 0 && folder[i] != L'\\'; i--)
        folder[i] = 0;

    // Sem pedir nada, o Windows solta o programa do pacote só pela metade, porque ele está na pasta do pacote. Nesse estado,
    // a primeira thread que termina entra em laço dentro do Windows e a janela trava. Mantido no pacote, ele funciona normal.
    DWORD policy = KEEP_IN_PACKAGE;
    SIZE_T size = 0;
    InitializeProcThreadAttributeList(NULL, 1, 0, &size);
    LPPROC_THREAD_ATTRIBUTE_LIST attributes = (LPPROC_THREAD_ATTRIBUTE_LIST)HeapAlloc(GetProcessHeap(), HEAP_ZERO_MEMORY, size);
    if (!attributes)
        return E_OUTOFMEMORY;
    if (!InitializeProcThreadAttributeList(attributes, 1, 0, &size))
    {
        HRESULT failed = HRESULT_FROM_WIN32(GetLastError());
        HeapFree(GetProcessHeap(), 0, attributes);
        return failed;
    }

    STARTUPINFOEXW startup;
    PROCESS_INFORMATION process;
    ZeroMemory(&startup, sizeof(startup));
    ZeroMemory(&process, sizeof(process));
    startup.StartupInfo.cb = sizeof(startup);
    startup.lpAttributeList = attributes;
    HRESULT hr = S_OK;
    if (!UpdateProcThreadAttribute(attributes, 0, ATTRIBUTE_APP_POLICY, &policy, sizeof(policy), NULL, NULL)
        || !CreateProcessW(exe, commandLine, NULL, NULL, FALSE, EXTENDED_STARTUPINFO_PRESENT, NULL, folder, &startup.StartupInfo, &process))
        hr = HRESULT_FROM_WIN32(GetLastError());
    DeleteProcThreadAttributeList(attributes);
    HeapFree(GetProcessHeap(), 0, attributes);
    if (FAILED(hr))
        return hr;
    // Explorer owns the foreground; let the program bring its window to the front.
    AllowSetForegroundWindow(process.dwProcessId);
    CloseHandle(process.hThread);
    CloseHandle(process.hProcess);
    return S_OK;
}

// ---- IExplorerCommand ------------------------------------------------------------------------------------------

typedef struct Command
{
    IExplorerCommand iface;
    volatile LONG refs;
} Command;

static HRESULT STDMETHODCALLTYPE Command_QueryInterface(IExplorerCommand *self, REFIID riid, void **result)
{
    if (!result)
        return E_POINTER;
    if (SameGuid(riid, &kIidUnknown) || SameGuid(riid, &kIidExplorerCommand))
    {
        *result = self;
        IExplorerCommand_AddRef(self);
        return S_OK;
    }
    *result = NULL;
    return E_NOINTERFACE;
}

static ULONG STDMETHODCALLTYPE Command_AddRef(IExplorerCommand *self)
{
    return (ULONG)InterlockedIncrement(&((Command *)self)->refs);
}

static ULONG STDMETHODCALLTYPE Command_Release(IExplorerCommand *self)
{
    LONG refs = InterlockedDecrement(&((Command *)self)->refs);
    if (refs == 0)
    {
        HeapFree(GetProcessHeap(), 0, self);
        InterlockedDecrement(&g_locks);
    }
    return (ULONG)refs;
}

static HRESULT STDMETHODCALLTYPE Command_GetTitle(IExplorerCommand *self, IShellItemArray *items, LPWSTR *name)
{
    (void)self;
    if (!name)
        return E_POINTER;
    *name = NULL;
    return SHStrDupW(KindOf(items) == 1 ? TITLE_PDF : TITLE_OTHER, name);
}

static HRESULT STDMETHODCALLTYPE Command_GetIcon(IExplorerCommand *self, IShellItemArray *items, LPWSTR *icon)
{
    (void)self;
    (void)items;
    if (!icon)
        return E_POINTER;
    *icon = NULL;
    WCHAR path[1024];
    if (!PathNextToModule(APP_EXE L",0", path, ARRAYSIZE(path)))
        return E_FAIL;
    return SHStrDupW(path, icon);
}

static HRESULT STDMETHODCALLTYPE Command_GetToolTip(IExplorerCommand *self, IShellItemArray *items, LPWSTR *tip)
{
    (void)self;
    (void)items;
    if (tip)
        *tip = NULL;
    return E_NOTIMPL;
}

static HRESULT STDMETHODCALLTYPE Command_GetCanonicalName(IExplorerCommand *self, GUID *name)
{
    (void)self;
    if (!name)
        return E_POINTER;
    *name = kClsidCommand;
    return S_OK;
}

/// Aparece só quando todos os escolhidos são arquivos em disco de um tipo conhecido.
static HRESULT STDMETHODCALLTYPE Command_GetState(IExplorerCommand *self, IShellItemArray *items, BOOL okToBeSlow,
                                                  EXPCMDSTATE *state)
{
    (void)self;
    (void)okToBeSlow;
    if (!state)
        return E_POINTER;
    *state = ECS_HIDDEN;
    const SFGAOF wanted = SFGAO_FILESYSTEM | SFGAO_STREAM;
    SFGAOF attributes = 0;
    if (items && SUCCEEDED(IShellItemArray_GetAttributes(items, SIATTRIBFLAGS_AND, wanted, &attributes))
        && (attributes & wanted) == wanted && KindOf(items) != 0)
        *state = ECS_ENABLED;
    return S_OK;
}

static HRESULT STDMETHODCALLTYPE Command_Invoke(IExplorerCommand *self, IShellItemArray *items, IBindCtx *context)
{
    (void)self;
    (void)context;
    if (!items)
        return E_INVALIDARG;
    WCHAR exe[1024];
    if (!PathNextToModule(APP_EXE, exe, ARRAYSIZE(exe)))
        return E_FAIL;

    DWORD count = 0;
    HRESULT hr = IShellItemArray_GetCount(items, &count);
    if (FAILED(hr))
        return hr;

    Text args = {0};
    DWORD added = 0;
    for (DWORD i = 0; i < count && SUCCEEDED(hr); i++)
    {
        IShellItem *item = NULL;
        if (FAILED(IShellItemArray_GetItemAt(items, i, &item)))
            continue;
        LPWSTR path = NULL;
        if (SUCCEEDED(IShellItem_GetDisplayName(item, SIGDN_FILESYSPATH, &path)) && path)
        {
            if (added > 0 && args.length + (SIZE_T)lstrlenW(path) + 4 > MAX_COMMAND_LINE)
            {
                hr = args.failed ? E_OUTOFMEMORY : StartApp(exe, args.data);
                TextFree(&args);
                added = 0;
            }
            if (added == 0)
            {
                TextAppend(&args, L"\"");
                TextAppend(&args, exe);
                TextAppend(&args, L"\" --comprimir");
            }
            TextAppend(&args, L" \"");
            TextAppend(&args, path);
            TextAppend(&args, L"\"");
            added++;
            CoTaskMemFree(path);
        }
        IShellItem_Release(item);
    }
    if (SUCCEEDED(hr) && added > 0)
        hr = args.failed ? E_OUTOFMEMORY : StartApp(exe, args.data);
    TextFree(&args);
    return hr;
}

static HRESULT STDMETHODCALLTYPE Command_GetFlags(IExplorerCommand *self, EXPCMDFLAGS *flags)
{
    (void)self;
    if (!flags)
        return E_POINTER;
    *flags = ECF_DEFAULT;
    return S_OK;
}

static HRESULT STDMETHODCALLTYPE Command_EnumSubCommands(IExplorerCommand *self, IEnumExplorerCommand **commands)
{
    (void)self;
    if (commands)
        *commands = NULL;
    return E_NOTIMPL;
}

static IExplorerCommandVtbl g_commandVtbl = {
    Command_QueryInterface,
    Command_AddRef,
    Command_Release,
    Command_GetTitle,
    Command_GetIcon,
    Command_GetToolTip,
    Command_GetCanonicalName,
    Command_GetState,
    Command_Invoke,
    Command_GetFlags,
    Command_EnumSubCommands,
};

// ---- IClassFactory (a single static instance) ------------------------------------------------------------------

static HRESULT STDMETHODCALLTYPE Factory_QueryInterface(IClassFactory *self, REFIID riid, void **result)
{
    if (!result)
        return E_POINTER;
    if (SameGuid(riid, &kIidUnknown) || SameGuid(riid, &kIidClassFactory))
    {
        *result = self;
        IClassFactory_AddRef(self);
        return S_OK;
    }
    *result = NULL;
    return E_NOINTERFACE;
}

static ULONG STDMETHODCALLTYPE Factory_AddRef(IClassFactory *self)
{
    (void)self;
    return (ULONG)InterlockedIncrement(&g_locks);
}

static ULONG STDMETHODCALLTYPE Factory_Release(IClassFactory *self)
{
    (void)self;
    return (ULONG)InterlockedDecrement(&g_locks);
}

static HRESULT STDMETHODCALLTYPE Factory_CreateInstance(IClassFactory *self, IUnknown *outer, REFIID riid, void **result)
{
    (void)self;
    if (!result)
        return E_POINTER;
    *result = NULL;
    if (outer)
        return CLASS_E_NOAGGREGATION;
    Command *command = (Command *)HeapAlloc(GetProcessHeap(), HEAP_ZERO_MEMORY, sizeof(Command));
    if (!command)
        return E_OUTOFMEMORY;
    command->iface.lpVtbl = &g_commandVtbl;
    command->refs = 1;
    InterlockedIncrement(&g_locks);
    HRESULT hr = Command_QueryInterface(&command->iface, riid, result);
    Command_Release(&command->iface); // the caller's reference (if any) keeps it alive
    return hr;
}

static HRESULT STDMETHODCALLTYPE Factory_LockServer(IClassFactory *self, BOOL lock)
{
    (void)self;
    if (lock)
        InterlockedIncrement(&g_locks);
    else
        InterlockedDecrement(&g_locks);
    return S_OK;
}

static IClassFactoryVtbl g_factoryVtbl = {
    Factory_QueryInterface,
    Factory_AddRef,
    Factory_Release,
    Factory_CreateInstance,
    Factory_LockServer,
};
static IClassFactory g_factory = {&g_factoryVtbl};

// ---- DLL exports -----------------------------------------------------------------------------------------------

HRESULT __stdcall DllGetClassObject(REFCLSID clsid, REFIID riid, void **result)
{
    if (!result)
        return E_POINTER;
    *result = NULL;
    if (!SameGuid(clsid, &kClsidCommand))
        return CLASS_E_CLASSNOTAVAILABLE;
    return Factory_QueryInterface(&g_factory, riid, result);
}

HRESULT __stdcall DllCanUnloadNow(void)
{
    return g_locks == 0 ? S_OK : S_FALSE;
}

// Entry point (there is no C runtime to initialise).
BOOL WINAPI DllMain(HINSTANCE instance, DWORD reason, LPVOID reserved)
{
    (void)reserved;
    if (reason == DLL_PROCESS_ATTACH)
    {
        g_module = instance;
        DisableThreadLibraryCalls(instance);
    }
    return TRUE;
}
