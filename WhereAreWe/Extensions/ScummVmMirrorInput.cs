using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WhereAreWe.Extended
{
    public static partial class ScummVmBridge
    {
        // Exact supported binary: StringInput::execute -> Input::getString.
        // Unlike _mirror/_mirrorId, this live frame proves the pending input type.
        sealed class NativeMirrorInput
        {
            public State ContextState;
            public long Dialog, Event, LineAddress;
            public string Text;
            public int Side;
            public string Token;
        }

        sealed class MirrorInputBinding
        {
            public State State;
            public NativeUiSelection Ui;
            public long Engine, Scripts, Event, LineAddress;
            public byte[] ScriptFields, EventTable, EventHeader, Arguments;
        }

        static bool MirrorUiReady(NativeUiSelection ui)
        {
            return ui != null && ui.GameMode == 0 && ui.InputActive && ui.SpellMessage &&
                !ui.Inventory && !ui.CharacterInfo && !ui.SpellList && !ui.TownPortal &&
                !ui.SpellTarget && !ui.SpellElement && !ui.BattleDialog;
        }

        static bool ClassifyMirrorFrame(long pc, long scripts, long frameScripts,
            ulong inputType, long dialog, long dialogEngine, long engine)
        {
            return pc == 0x24b4d67 && scripts > 0 && scripts == frameScripts &&
                inputType == 0 && dialog > 0 && engine > 0 && dialogEngine == engine;
        }

        static bool SameMirrorUi(NativeUiSelection a, NativeUiSelection b)
        {
            return MirrorUiReady(a) && MirrorUiReady(b) && a.Mode == b.Mode &&
                a.GameMode == b.GameMode && a.LocationAction == b.LocationAction &&
                a.PrimaryDialog == b.PrimaryDialog && a.Dismiss == b.Dismiss;
        }

        static MirrorInputBinding ReadMirrorInputBinding(object hacker)
        {
            var state = Current(hacker);
            var ui = ReadNativeUiSelection(hacker);
            if (state == null || !MirrorUiReady(ui)) return null;
            var scripts = ReadNativeScripts(hacker);
            if (scripts == null || !SameReadContext(state, scripts.State, true)) return null;
            var process = (Process)Field("m_processGame").GetValue(hacker);
            if (!Supported(process)) return null;
            long engine = Pointer(state.Handle, Pointer(state.Handle,
                process.MainModule.BaseAddress.ToInt64() + 0x6802c60));
            long root = Pointer(state.Handle, engine + 0x108);
            var pause = new byte[4];
            if (engine <= 0 || root <= 0 || Pointer(state.Handle, root) != engine ||
                Pointer(state.Handle, engine + 0xd8) != state.MapAddress ||
                Pointer(state.Handle, engine + 0xe0) != state.Party ||
                !Read(state.Handle,engine+0x70,pause)||I(pause,0)!=0) return null;
            var fields = new byte[0x38];
            var table = new byte[32];
            if (!Read(state.Handle, root, fields) || !Read(state.Handle, state.MapAddress + 0x8748, table) ||
                I(table, 4) != scripts.Count || BitConverter.ToInt64(table, 8) != scripts.Events) return null;
            long eventAddress = BitConverter.ToInt64(fields, 0x30);
            long delta = eventAddress - scripts.Events;
            if (eventAddress <= 0 || delta < 0 || delta % 32 != 0 || delta / 32 >= scripts.Count) return null;
            var entry = scripts.Lines[(int)(delta / 32)];
            if (entry.Address != eventAddress || (entry.Opcode != 0x15 && entry.Opcode != 0x37) ||
                entry.Arguments.Length < 4 || entry.Arguments[0] != 0 || I(fields, 0x0c) != entry.Line) return null;
            return new MirrorInputBinding { State = state, Ui = ui, Engine = engine, Scripts = root,
                Event = eventAddress, ScriptFields = fields, EventTable = table,
                EventHeader = entry.Header, Arguments = entry.Arguments };
        }

        static bool MirrorInputBindingCurrent(object hacker, MirrorInputBinding before)
        {
            if (before == null) return false;
            var after = ReadMirrorInputBinding(hacker);
            return after != null && SameReadContext(before.State, after.State, true) &&
                SameMirrorUi(before.Ui, after.Ui) && before.Engine == after.Engine &&
                before.Scripts == after.Scripts && before.Event == after.Event &&
                SameBytes(before.ScriptFields, after.ScriptFields) &&
                SameBytes(before.EventTable, after.EventTable) &&
                SameBytes(before.EventHeader, after.EventHeader) && SameBytes(before.Arguments, after.Arguments);
        }

        static long ReadMirrorInputFrame(object hacker, MirrorInputBinding binding)
        {
            var state = binding.State;
            var process = (Process)Field("m_processGame").GetValue(hacker);
            return ReadNativeWindowFrame(process,state.Handle,0x24b4d67,
                    delegate(IntPtr context,long sp,long stack,long end)
                    {
                        long dialog = Marshal.ReadInt64(context, 168);
                        long dialogEngine = dialog > 0 ? Pointer(state.Handle, dialog + 8) : 0;
                        if (!ClassifyMirrorFrame(0x24b4d67, binding.Scripts, Marshal.ReadInt64(context, 144),
                            unchecked((ulong)Marshal.ReadInt64(context, 224)), dialog, dialogEngine, binding.Engine)) return 0;
                        // StringInput::execute constructs its local Common::String
                        // at caller RSP+0x50 and keeps that address in R14.
                        long line = Marshal.ReadInt64(context,232);
                        if(line==sp+0x50&&line>=stack&&line+48<=end)binding.LineAddress=line;
                        return dialog;
                    });
        }

        delegate long NativeWindowFrameReader(IntPtr context,long sp,long stack,long end);

        static long ReadNativeWindowFrame(Process process,IntPtr handle,long returnRva,NativeWindowFrameReader readFrame)
        {
            if (!Supported(process)) return 0;
            process.Refresh();
            uint owner;
            IntPtr window = process.MainWindowHandle;
            uint tid = GetWindowThreadProcessId(window, out owner);
            if (window == IntPtr.Zero || tid == 0 || owner != (uint)process.Id || ShopSymbolsLibrary == IntPtr.Zero) return 0;
            IntPtr table = ShopGetProcAddress(ShopSymbolsLibrary, "SymFunctionTableAccess64");
            IntPtr module = ShopGetProcAddress(ShopSymbolsLibrary, "SymGetModuleBase64");
            if (table == IntPtr.Zero || module == IntPtr.Zero) return 0;
            long image = process.MainModule.BaseAddress.ToInt64();
            long imageEnd = image + process.MainModule.ModuleMemorySize;
            lock (ShopSymbolsLock)
            {
                if (!SymInitialize(handle, "", true)) return 0;
                IntPtr thread = IntPtr.Zero, allocation = IntPtr.Zero, frame = IntPtr.Zero;
                try
                {
                    thread = ShopOpenThread(0x4a, false, tid);
                    if (thread == IntPtr.Zero || GetProcessIdOfThread(thread) != (uint)process.Id) return 0;
                    allocation = Marshal.AllocHGlobal(0x4e0);
                    var context = new IntPtr((allocation.ToInt64() + 15) & ~15L);
                    frame = Marshal.AllocHGlobal(1024);
                    Marshal.Copy(new byte[0x4d0], 0, context, 0x4d0);
                    Marshal.Copy(new byte[1024], 0, frame, 1024);
                    Marshal.WriteInt32(context, 48, 0x100003);
                    byte[] stackBytes = null;
                    long stack = 0, end = 0;
                    uint previous = ShopSuspendThread(thread);
                    if (previous == uint.MaxValue) return 0;
                    try
                    {
                        // Capture only; all unwinding occurs after the unconditional resume.
                        if (previous != 0 || !ShopGetThreadContext(thread, context)) return 0;
                        stack = Marshal.ReadInt64(context, 152);
                        ShopMemoryRegion region;
                        if (VirtualQueryEx(handle, new IntPtr(stack), out region,
                            new UIntPtr((uint)Marshal.SizeOf(typeof(ShopMemoryRegion)))) == UIntPtr.Zero ||
                            region.State != 0x1000 || (region.Protect & 0x101) != 0) return 0;
                        end = region.Base.ToInt64() + (long)region.Size.ToUInt64();
                        if (stack <= 0 || end <= stack || end - stack > 1048576) return 0;
                        stackBytes = new byte[(int)(end - stack)];
                        if (!Read(handle, stack, stackBytes)) return 0;
                    }
                    finally { ShopResumeThread(thread); }
                    foreach (int offset in new[] { 0, 32, 48 }) Marshal.WriteInt32(frame, offset + 12, 3);
                    Marshal.WriteInt64(frame, 0, Marshal.ReadInt64(context, 248));
                    Marshal.WriteInt64(frame, 32, Marshal.ReadInt64(context, 160));
                    Marshal.WriteInt64(frame, 48, stack);
                    ShopStackRead reader = delegate(IntPtr ignored, ulong address, IntPtr buffer, uint size, out uint done)
                    {
                        done = 0;
                        if (size == 0 || size > 1048576 || address > long.MaxValue || address + size < address) return false;
                        long at = (long)address;
                        if (at >= stack && at < end)
                        {
                            if (size > end - at) return false;
                            Marshal.Copy(stackBytes, (int)(at - stack), buffer, (int)size);
                            done = size; return true;
                        }
                        ShopMemoryRegion region;
                        if (VirtualQueryEx(handle, new IntPtr(at), out region,
                            new UIntPtr((uint)Marshal.SizeOf(typeof(ShopMemoryRegion)))) == UIntPtr.Zero ||
                            region.State != 0x1000 || region.Type != 0x1000000 || (region.Protect & 0x101) != 0 ||
                            at < region.Base.ToInt64() || size > region.Base.ToInt64() + (long)region.Size.ToUInt64() - at) return false;
                        var bytes = new byte[(int)size];
                        if (!Read(handle, at, bytes)) return false;
                        Marshal.Copy(bytes, 0, buffer, bytes.Length); done = size; return true;
                    };
                    long last = 0;
                    var time = Stopwatch.StartNew();
                    for (int i = 0; i < 48 && time.ElapsedMilliseconds < 25; i++)
                    {
                        if (!StackWalk64(0x8664, handle, thread, frame, context, reader, table, module, IntPtr.Zero)) return 0;
                        long pc = Marshal.ReadInt64(frame, 0), sp = Marshal.ReadInt64(frame, 48);
                        if (sp < stack || sp >= end || i > 0 && sp <= last || pc != Marshal.ReadInt64(context, 248)) return 0;
                        last = sp;
                        if (pc != image + returnRva) continue;
                        if (pc < image || pc >= imageEnd) return 0;
                        uint finalOwner;
                        if (GetWindowThreadProcessId(window, out finalOwner) != tid || finalOwner != owner ||
                            GetProcessIdOfThread(thread) != owner) return 0;
                        return readFrame(context,sp,stack,end);
                    }
                    return 0;
                }
                finally
                {
                    if (frame != IntPtr.Zero) Marshal.FreeHGlobal(frame);
                    if (allocation != IntPtr.Zero) Marshal.FreeHGlobal(allocation);
                    if (thread != IntPtr.Zero) ShopCloseThread(thread);
                    SymCleanup(handle);
                }
            }
        }

        static NativeMirrorInput ReadNativeMirrorInput(object hacker)
        {
            if (!IsScumm(hacker)) return null;
            try
            {
                var binding = ReadMirrorInputBinding(hacker);
                if (binding == null) return null;
                long dialog = ReadMirrorInputFrame(hacker, binding);
                if (dialog <= 0 || !MirrorInputBindingCurrent(hacker, binding) ||
                    Pointer(binding.State.Handle, dialog + 8) != binding.Engine) return null;
                byte[] text=binding.LineAddress==0?null:NativeString(binding.State,binding.LineAddress,30);
                return new NativeMirrorInput { ContextState = binding.State, Dialog = dialog, Event = binding.Event,
                    LineAddress=binding.LineAddress,Text=text==null?null:System.Text.Encoding.ASCII.GetString(text),
                    Side = binding.State.Side, Token = binding.Engine.ToString("x") + ":" + binding.Scripts.ToString("x") +
                        ":" + dialog.ToString("x") + ":" + binding.Event.ToString("x") + ":" + binding.State.Side +
                        ":" + binding.State.MapAddress.ToString("x") + ":" + Convert.ToBase64String(binding.EventHeader) +
                        ":" + Convert.ToBase64String(binding.Arguments) };
            }
            catch (System.ComponentModel.Win32Exception) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
        }

        [DllImport("user32.dll",EntryPoint="GetForegroundWindow")]static extern IntPtr MirrorForeground();
        [DllImport("user32.dll",EntryPoint="SetForegroundWindow")]static extern bool MirrorFocus(IntPtr window);
        [DllImport("user32.dll",EntryPoint="GetAsyncKeyState")]static extern short MirrorKeyState(int key);
        [DllImport("user32.dll",EntryPoint="VkKeyScanExW",CharSet=CharSet.Unicode)]static extern short MirrorScan(char value,IntPtr layout);
        [StructLayout(LayoutKind.Explicit,Size=40)]struct MirrorKeyInput {
            [FieldOffset(0)]public uint Type;[FieldOffset(8)]public ushort Key;
            [FieldOffset(10)]public ushort Scan;[FieldOffset(12)]public uint Flags;
        }
        [DllImport("user32.dll",EntryPoint="SendInput")]static extern uint MirrorSend(uint count,MirrorKeyInput[] input,int size);
        static bool MirrorTextMatches(string actual,string expected){return actual!=null&&expected!=null&&String.Equals(actual,expected,StringComparison.OrdinalIgnoreCase);}
        // AltGr can match ScummVM global shortcuts (notably Ctrl+Alt+0).
        // Only the already verified AltGr+Q path for raw @ remains admitted.
        static bool MirrorShortcutCollision(int key,int modifiers){return (modifiers&6)!=0&&!(key==81&&modifiers==6);}
        static bool MirrorWordAllowed(string word){if(String.IsNullOrEmpty(word)||word.Length>30)return false;foreach(char c in word)if(c<32||c>126)return false;return word[0]!=' ';}
        static bool MirrorPhysicalKey(IntPtr window,int key,int modifiers,out bool inputRejected){
            inputRejected=false;
            if(window==IntPtr.Zero||MirrorForeground()!=window||key<1||key>255||(modifiers&~7)!=0)return false;
            foreach(int held in new[]{0x10,0x11,0x12,0x5b,0x5c})if((MirrorKeyState(held)&0x8000)!=0)return false;
            uint windowOwner;var layout=GetKeyboardLayout(GetWindowThreadProcessId(window,out windowOwner));ushort keyScan=(ushort)(MapVirtualKeyEx((uint)key,0,layout)&255);if(keyScan==0)return false;
            var down=new System.Collections.Generic.List<MirrorKeyInput>();
            for(int i=0;i<3;i++)
            {
                if((modifiers&(1<<i))==0)continue;
                ushort modifier=(ushort)(i==0?0x10:i==1?0x11:0x12);
                ushort scan=(ushort)(MapVirtualKeyEx(modifier,0,layout)&255);
                if(scan==0)return false;
                down.Add(new MirrorKeyInput{Type=1,Key=modifier,Scan=scan});
            }
            down.Add(new MirrorKeyInput{Type=1,Key=(ushort)key,Scan=keyScan});
            if(MirrorForeground()!=window)return false;
            var presses=down.ToArray();
            uint sent=MirrorSend((uint)presses.Length,presses,40);
            inputRejected=sent==0;
            var releases=MirrorKeyReleases(presses,sent);
            uint released=0;
            try
            {
                if(sent==presses.Length)System.Threading.Thread.Sleep(50);
            }
            finally
            {
                if(releases.Length!=0)released=MirrorSend((uint)releases.Length,releases,40);
            }
            return sent==presses.Length&&released==releases.Length;
        }
        static MirrorKeyInput[] MirrorKeyReleases(MirrorKeyInput[] presses,uint sent)
        {
            int count=(int)Math.Min((uint)presses.Length,sent);
            var result=new MirrorKeyInput[count];
            for(int i=0;i<count;i++)
            {
                var release=presses[count-1-i];
                release.Flags|=2;
                result[i]=release;
            }
            return result;
        }
        static NativeMirrorInput WaitMirrorText(object hacker,string token,string expected,Func<bool> cancelled){
            var time=Stopwatch.StartNew();while(time.ElapsedMilliseconds<1600){if(cancelled())return null;var value=ReadNativeMirrorInput(hacker);if(value!=null){if(value.Token!=token)return null;if(MirrorTextMatches(value.Text,expected))return value;}System.Threading.Thread.Sleep(25);}return null;
        }
        static NativeMirrorInput RetryMirrorInput(object hacker, Func<bool> cancelled)
        {
            for (int attempt = 0; attempt < 4 && !cancelled(); attempt++)
            {
                var input = ReadNativeMirrorInput(hacker);
                if (input != null) return input;
                if (attempt < 3) System.Threading.Thread.Sleep(25);
            }
            return null;
        }
        static string TransferMirrorTarget(object hacker,MirrorTarget target,string token,Func<bool> cancelled){
            return TransferMirrorTargetLocalized(hacker,target,token,cancelled,true);
        }

        static string TransferMirrorTargetLocalized(object hacker,MirrorTarget target,string token,Func<bool> cancelled,bool german){
            if(target==null||cancelled==null||cancelled())return (german?"Die Spiegelabfrage ist nicht mehr verfügbar.":"The mirror prompt is no longer available.");
            if(target.Inputs.Length==0||!MirrorWordAllowed(target.Inputs[0]))return (german?"Dieses Ziel kann nicht automatisch eingegeben werden.":"This destination cannot be entered automatically.");
            var context=RetryMirrorInput(hacker,cancelled);
            if(cancelled()||context==null||context.Token!=token||context.Side!=target.Side||context.Text==null)return (german?"Bitte den Reisespiegel erneut ansprechen.":"Open the travel mirror again.");
            var process=(Process)Field("m_processGame").GetValue(hacker);process.Refresh();var window=process.MainWindowHandle;uint owner;uint thread=GetWindowThreadProcessId(window,out owner);
            if(owner!=(uint)process.Id||thread==0||!Supported(process))return (german?"Das Spielfenster ist nicht mehr verfügbar.":"The game window is no longer available.");
            bool? english=MirrorGameLanguage(process.MainWindowTitle);
            var catalog=english.HasValue?GetMirrorCatalog(english.Value):null;
            if(catalog==null||Array.IndexOf(catalog.Targets,target)<0)
                return german?"Für die Sprache der laufenden Partie ist kein geprüfter Zielkatalog verfügbar.":"No verified destination catalog is available for the running game's language.";
            Func<string,bool> sameInput=expected=>{
                var current=RetryMirrorInput(hacker,cancelled);
                return !cancelled()&&current!=null&&current.Token==token&&MirrorTextMatches(current.Text,expected);
            };
            Func<char,string,bool?> post=(character,expected)=>{
                var key=MirrorPostedKey(character);
                if(key!=System.Windows.Forms.Keys.None)
                    return SendNativeKeysGuarded(hacker,new[]{key},50,()=>sameInput(expected));
                var layout=GetKeyboardLayout(thread);
                key=MirrorPunctuationKey(character,layout);
                if(key==System.Windows.Forms.Keys.None)return null;
                return SendNativeKeysGuarded(hacker,new[]{key},50,()=>GetKeyboardLayout(thread)==layout&&sameInput(expected));
            };
            string error;
            var initialLayout=GetKeyboardLayout(thread);
            string suffix=target.Inputs[0].Substring(MirrorPrefixLength(context.Text,target.Inputs[0]));
            if(!Array.Exists(suffix.ToCharArray(),c=>MirrorPostedKey(c)==System.Windows.Forms.Keys.None&&
                 MirrorPunctuationKey(c,initialLayout)==System.Windows.Forms.Keys.None)){
                error=TypeMirrorTargetWord(hacker,target,token,cancelled,context.Text,german,(c,expected)=>post(c,expected)==true);
            }else{
                using(var keyboard=AcquireMirrorLayout(process,window,thread,target.Inputs[0])){
                    if(!keyboard.Ready){
                        if(!keyboard.Restore())return (german?"Die Tastatureinstellung konnte nicht vollständig zurückgestellt werden. Die Reise wurde nicht bestätigt.":"The keyboard settings could not be restored completely. Travel was not confirmed.");
                        var current=RetryMirrorInput(hacker,cancelled);
                        if(current==null||current.Token!=token||current.Text==null)return (german?"Bitte den Reisespiegel erneut ansprechen.":"Open the travel mirror again.");
                        return (german?"Die automatische Zeicheneingabe ist nicht verfügbar.\r\n":"Automatic character input is unavailable.\r\n")+MirrorManualStepsLocalized(current.Text,target.Inputs[0],german);
                    }
                    var layout=keyboard.Layout;
                    bool inputRejected=false;
                    MirrorFocus(window);System.Threading.Thread.Sleep(80);
                    error=MirrorForeground()!=window?(german?"Bitte ScummVM aktivieren und die Reise erneut wählen.":"Activate ScummVM and select the destination again."):
                        TypeMirrorTargetWord(hacker,target,token,cancelled,context.Text,german,(c,expected)=>{
                        var posted=post(c,expected);
                        if(posted.HasValue)return posted.Value;
                        if(!sameInput(expected))return false;
                        short scan=MirrorScan(c,layout);
                        return scan!=-1&&GetKeyboardLayout(thread)==layout&&!MirrorShortcutCollision(scan&255,(scan>>8)&255)&&
                            MirrorPhysicalKey(window,scan&255,(scan>>8)&255,out inputRejected);
                    });
                    if(!keyboard.Restore())return (german?"Die Tastatureinstellung konnte nicht vollständig zurückgestellt werden. Die Reise wurde nicht bestätigt.":"The keyboard settings could not be restored completely. Travel was not confirmed.");
                    if(inputRejected&&!cancelled())
                    {
                        var current=RetryMirrorInput(hacker,cancelled);
                        if(cancelled()||current==null||current.Token!=token||current.Text==null)return error;
                        return MirrorManualEntryHintLocalized(current.Text,target.Inputs[0],german);
                    }
                }
            }
            if(error!=null)return error;
            var final=WaitMirrorText(hacker,token,target.Inputs[0],cancelled);if(cancelled()||final==null)return (german?"Reiseziel nicht vollständig bestätigt.":"The full destination could not be verified.");
            if(!SendNativeKeysGuarded(hacker,new[]{System.Windows.Forms.Keys.Enter},30,()=>sameInput(target.Inputs[0])))return (german?"Die Reise wurde nicht bestätigt.":"Travel was not confirmed.");
            return null;
        }
        static string MirrorManualEntryHint(string observed, string target)
        {
            return MirrorManualEntryHintLocalized(observed,target,true);
        }
        static string MirrorManualEntryHintLocalized(string observed,string target,bool german)
        {
            return (german?"Windows hat die automatische Tastatureingabe abgelehnt.\r\n":"Windows rejected automatic keyboard input.\r\n")+MirrorManualStepsLocalized(observed,target,german);
        }
        static string MirrorManualSteps(string observed, string target)
        {
            return MirrorManualStepsLocalized(observed,target,true);
        }
        static string MirrorManualStepsLocalized(string observed,string target,bool german)
        {
            bool keepPrefix=observed.Length>0&&MirrorPrefixLength(observed,target)==observed.Length;
            string word=keepPrefix?target.Substring(observed.Length):target;
            if(!german)
            {
                string english=keepPrefix
                    ? word.Length==0?"The destination is already entered. Press Enter.":"Enter the rest, “"+word+"”, then press Enter."
                    : "Clear any partial text, type “"+word+"”, then press Enter.";
                return english+(word.IndexOf('@')>=0?"\r\nOn a German keyboard, Ctrl + Alt + Q enters @, which the game displays as ß.":"");
            }
            string instruction=keepPrefix
                ? word.Length==0?"Das Zielwort steht bereits im Spiel. Bestätige mit Enter.":"Ergänze „"+word+"“ und bestätige mit Enter."
                :
                "Lösche ggf. den angefangenen Text. Tippe „"+word+"“ ein und bestätige mit Enter.";
            return instruction+
                (word.IndexOf('@')>=0?"\r\nAuf deutscher Tastatur: Strg + Alt + Q für @. Im Spiel erscheint ß.":"");
        }
        static System.Windows.Forms.Keys MirrorPostedKey(char character)
        {
            if(character=='\b')return System.Windows.Forms.Keys.Back;
            if(character==' ')return System.Windows.Forms.Keys.Space;
            if(character>='a'&&character<='z')return (System.Windows.Forms.Keys)char.ToUpperInvariant(character);
            if(character>='0'&&character<='9')return (System.Windows.Forms.Keys)character;
            return System.Windows.Forms.Keys.None;
        }
        static System.Windows.Forms.Keys MirrorPunctuationKey(char character,IntPtr layout)
        {
            if(character!='-'&&character!='\'')return System.Windows.Forms.Keys.None;
            var key=(System.Windows.Forms.Keys)MirrorScan(character,layout);
            switch(key)
            {
                case System.Windows.Forms.Keys.OemMinus:
                case System.Windows.Forms.Keys.OemQuotes:
                case System.Windows.Forms.Keys.OemQuestion:
                    return key;
                default:
                    return System.Windows.Forms.Keys.None;
            }
        }
        static bool MirrorSuffixRequiresLayout(string current, string target)
        {
            for (int i = MirrorPrefixLength(current, target); i < target.Length; i++)
                if (MirrorPostedKey(target[i]) == System.Windows.Forms.Keys.None) return true;
            return false;
        }
        static int MirrorPrefixLength(string current, string target)
        {
            int length = Math.Min(current.Length, target.Length);
            int prefix = 0;
            while (prefix < length && String.Compare(current, prefix, target, prefix, 1, StringComparison.OrdinalIgnoreCase) == 0)
                prefix++;
            return prefix;
        }
        static string TypeMirrorTargetWord(object hacker,MirrorTarget target,string token,Func<bool> cancelled,string initialText,bool german,Func<char,string,bool> send){
            string expected=initialText;
            int prefix=MirrorPrefixLength(expected,target.Inputs[0]);
            while(expected.Length>prefix){if(cancelled())return (german?"Übertragung abgebrochen.":"Input cancelled.");var fresh=WaitMirrorText(hacker,token,expected,cancelled);if(fresh==null)return (german?"Die Eingabe hat sich geändert. Reise nicht bestätigt.":"The input changed. Travel was not confirmed.");
                if(!send('\b',expected))return (german?"Tastatureingabe derzeit nicht möglich.":"Keyboard input is currently unavailable.");expected=expected.Substring(0,expected.Length-1);if(WaitMirrorText(hacker,token,expected,cancelled)==null)return (german?"Eingabe nicht bestätigt. Es wurde keine Reise ausgelöst.":"The input could not be verified. Travel was not triggered.");}
            foreach(char c in target.Inputs[0].Substring(prefix)){if(cancelled())return (german?"Übertragung abgebrochen.":"Input cancelled.");var fresh=WaitMirrorText(hacker,token,expected,cancelled);if(fresh==null)return (german?"Die Spiegelabfrage hat sich geändert. Reise nicht bestätigt.":"The mirror prompt changed. Travel was not confirmed.");
                if(!send(c,expected))return (german?"Dieses Zeichen konnte nicht eingegeben werden. Reise nicht bestätigt.":"This character could not be entered. Travel was not confirmed.");
                expected+=c;if(WaitMirrorText(hacker,token,expected,cancelled)==null)return (german?"Eingabe nicht bestätigt. Es wurde keine Reise ausgelöst.":"The input could not be verified. Travel was not triggered.");}
            return null;
        }
    }
}
