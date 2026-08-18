using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json;
using GBFR.EST.ColorStudio.Core;

namespace GBFR.EST.ColorStudio.Editor;

public sealed class MainForm:Form
{
    private readonly BindingList<CharacterColorProfile> _characters=[];
    private readonly ListBox _characterProfiles=new(){Dock=DockStyle.Fill,DisplayMember=nameof(CharacterColorProfile.Name)};
    private readonly TextBox _profileName=new(){Dock=DockStyle.Fill},_author=new(){Dock=DockStyle.Fill},_description=new(){Dock=DockStyle.Fill,Multiline=true,Height=55};
    private readonly ComboBox _character=new(){Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList},_palette=new(){Dock=DockStyle.Fill,DropDownStyle=ComboBoxStyle.DropDownList};
    private readonly TextBox _paletteName=new(){Dock=DockStyle.Fill};
    private readonly ListBox _weapons=new(){Width=360,Height=66};
    private readonly TableLayoutPanel _characterCards=NewCardPanel(),_weaponCards=NewCardPanel(),_auxiliaryCards=NewCardPanel();
    private readonly TabControl _layerTabs=new(){Dock=DockStyle.Fill};
    private readonly ToolTip _tips=new(){AutoPopDelay=12000,InitialDelay=300,ReshowDelay=100};
    private ColorTarget? _selectedTarget;
    private readonly DataGridView _discovery=new(){Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AutoGenerateColumns=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill};
    private readonly BindingList<DiscoveryFinding> _findings=[];
    private readonly Label _runtime=new(){Dock=DockStyle.Bottom,Height=42,Padding=new Padding(12),Text="Runtime: start the game through Reloaded II."},_discoveryState=new(){AutoSize=true,Text="Discovery: stopped"};
    private readonly TextBox _captureName=new(){Width=170,PlaceholderText="Capture name / skill"};
    private readonly ComboBox _discoveryCharacter=new(){Width=210,DropDownStyle=ComboBoxStyle.DropDownList};
    private readonly Button _captureToggle=new(){Text="Start source probe",AutoSize=true,Padding=new Padding(7,3,7,3)};
    private readonly System.Windows.Forms.Timer _timer=new(){Interval=1000};
    private string? _profilePath;private bool _loading,_captureRunning;

    public MainForm()
    {
        Text="GBFR EST Color Studio — Character Palettes";Width=1250;Height=800;MinimumSize=new Size(1000,680);StartPosition=FormStartPosition.CenterScreen;
        foreach(var entry in CharacterCatalog.Entries){_character.Items.Add(entry);_discoveryCharacter.Items.Add(entry);}_discoveryCharacter.SelectedIndex=Array.FindIndex(CharacterCatalog.Entries,x=>x.Code=="PL2600");_characterProfiles.DataSource=_characters;_characterProfiles.SelectedIndexChanged+=(_,_)=>LoadCharacterProfile();
        var header=new Panel{Dock=DockStyle.Top,Height=62,BackColor=Color.FromArgb(35,39,47)};header.Controls.Add(new Label{Text="GBFR EST Color Studio",ForeColor=Color.White,Font=new Font(Font.FontFamily,18,FontStyle.Bold),AutoSize=true,Location=new Point(14,14)});
        var split=new SplitContainer{Dock=DockStyle.Fill,SplitterDistance=300,FixedPanel=FixedPanel.Panel1};split.Panel1.Controls.Add(BuildCharacterList());split.Panel2.Controls.Add(BuildTabs());
        Controls.Add(split);Controls.Add(BuildCommandBar());Controls.Add(_runtime);Controls.Add(header);WireEvents();_timer.Tick+=(_,_)=>{RefreshRuntime();RefreshDiscovery();};_timer.Start();Shown+=(_,_)=>OpenInstalled();
    }

    private Control BuildCharacterList()
    {
        var p=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,Padding=new Padding(10)};p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.Controls.Add(new Label{Text="Character Profiles",Font=new Font(Font,FontStyle.Bold),AutoSize=true},0,0);p.Controls.Add(_characterProfiles,0,1);
        var buttons=new FlowLayoutPanel{AutoSize=true};buttons.Controls.Add(Button("Add",AddCharacter));buttons.Controls.Add(Button("Remove",RemoveCharacter));buttons.Controls.Add(Button("Import JSON",ImportProfile));buttons.Controls.Add(Button("Export JSON",ExportProfile));p.Controls.Add(buttons,0,2);return p;
    }
    private Control BuildTabs(){var tabs=new TabControl{Dock=DockStyle.Fill};var profile=new TabPage("Character Palette");profile.Controls.Add(BuildProfileEditor());var discovery=new TabPage("Discovery Capture");discovery.Controls.Add(BuildDiscovery());tabs.TabPages.Add(profile);tabs.TabPages.Add(discovery);return tabs;}
    private Control BuildProfileEditor()
    {
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,Padding=new Padding(12)};root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var meta=new TableLayoutPanel{Dock=DockStyle.Top,AutoSize=true,ColumnCount=4};meta.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,95));meta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));meta.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,95));meta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));Row(meta,0,"Profile",_profileName,"Character",_character);Row(meta,1,"Author",_author,"Description",_description);Row(meta,2,"Palette",_palette,"Palette name",_paletteName);
        var weaponPanel=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Fill,WrapContents=false};weaponPanel.Controls.Add(new Label{Text="Plausible external sources",AutoSize=true,Padding=new Padding(0,8,5,0)});weaponPanel.Controls.Add(_weapons);weaponPanel.Controls.Add(Button("Mark confirmed",ConfirmWeapon));weaponPanel.Controls.Add(Button("Remove irrelevant",RemoveWeapon));meta.Controls.Add(weaponPanel,0,3);meta.SetColumnSpan(weaponPanel,4);root.Controls.Add(meta,0,0);BuildLayerTabs();root.Controls.Add(_layerTabs,0,1);
        var actions=new FlowLayoutPanel{AutoSize=true};actions.Controls.Add(Button("Remove selected layer",RemoveTarget));actions.Controls.Add(Button("Add palette",AddPalette));actions.Controls.Add(Button("Duplicate palette",DuplicatePalette));actions.Controls.Add(Button("Delete palette",DeletePalette));root.Controls.Add(actions,0,2);return root;
    }
    private Control BuildDiscovery()
    {
        _discovery.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Owner",DataPropertyName=nameof(DiscoveryFinding.ObjectHex),FillWeight=55});_discovery.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Effect",DataPropertyName=nameof(DiscoveryFinding.EffectId),FillWeight=45});_discovery.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Runtime type",DataPropertyName=nameof(DiscoveryFinding.VtableHex),FillWeight=65});_discovery.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Samples",DataPropertyName=nameof(DiscoveryFinding.CaptureSamples),FillWeight=45});_discovery.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Active window",DataPropertyName=nameof(DiscoveryFinding.ActiveWindow),FillWeight=70});_discovery.Columns.Add(new DataGridViewTextBoxColumn{HeaderText="Native RGB peak",DataPropertyName=nameof(DiscoveryFinding.PeakRange)});_discovery.DataSource=_findings;
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=3,Padding=new Padding(10)};root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.RowStyles.Add(new RowStyle(SizeType.Percent,100));root.RowStyles.Add(new RowStyle(SizeType.AutoSize));root.Controls.Add(_discoveryState,0,0);root.Controls.Add(_discovery,0,1);
        var actions=new FlowLayoutPanel{AutoSize=true};actions.Controls.Add(_discoveryCharacter);actions.Controls.Add(_captureName);_captureToggle.Click+=(_,_)=>ToggleCapture();actions.Controls.Add(_captureToggle);actions.Controls.Add(Button("Commit results to selected profile",CommitCapture));actions.Controls.Add(Button("Attach selected auxiliary",AttachSelectedAuxiliary));actions.Controls.Add(Button("Resync VTables",ResyncVtables));actions.Controls.Add(Button("Clear",()=>DiscoveryCommand("Clear")));actions.Controls.Add(Button("Open reports",OpenReports));root.Controls.Add(actions,0,2);return root;
    }
    private Control BuildCommandBar(){var p=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=55,Padding=new Padding(10),FlowDirection=FlowDirection.RightToLeft,BackColor=Color.FromArgb(235,237,240)};var apply=Button("Apply Live",()=>Save(true));apply.BackColor=Color.MediumSeaGreen;apply.ForeColor=Color.White;apply.Font=new Font(Font,FontStyle.Bold);p.Controls.Add(apply);p.Controls.Add(Button("Save",()=>Save(false)));p.Controls.Add(Button("Reloaded Folder…",SelectReloadedFolder));return p;}

    private void WireEvents()
    {
        _profileName.TextChanged+=(_,_)=>Update(c=>c.Name=_profileName.Text,true);_author.TextChanged+=(_,_)=>Update(c=>c.Author=_author.Text);_description.TextChanged+=(_,_)=>Update(c=>c.Description=_description.Text);_character.SelectedIndexChanged+=(_,_)=>Update(c=>{if(_character.SelectedItem is CharacterEntry e){c.CharacterCode=e.Code;c.ObjectId=e.ObjectId;}});
        _palette.SelectedIndexChanged+=(_,_)=>{if(_loading)return;if(Current is not { } c||_palette.SelectedItem is not ColorPalette p)return;c.ActivePaletteId=p.Id;_paletteName.Text=p.Name;RefreshTargets();};_paletteName.TextChanged+=(_,_)=>{if(_loading||_palette.SelectedItem is not ColorPalette p)return;p.Name=_paletteName.Text;_palette.Refresh();};
    }
    private CharacterColorProfile? Current=>_characterProfiles.SelectedItem as CharacterColorProfile;private ColorPalette? ActivePalette=>Current?.Palettes.FirstOrDefault(x=>x.Id==Current.ActivePaletteId)??Current?.Palettes.FirstOrDefault();
    private void LoadCharacterProfile(){_loading=true;if(Current is { } c){_profileName.Text=c.Name;_author.Text=c.Author;_description.Text=c.Description;int characterIndex=Array.FindIndex(CharacterCatalog.Entries,x=>x.Code.Equals(c.CharacterCode,StringComparison.OrdinalIgnoreCase));_character.SelectedIndex=characterIndex;if(characterIndex>=0)_discoveryCharacter.SelectedIndex=characterIndex;_palette.Items.Clear();foreach(var p in c.Palettes)_palette.Items.Add(p);_palette.SelectedItem=c.Palettes.FirstOrDefault(x=>x.Id==c.ActivePaletteId)??c.Palettes.FirstOrDefault();_paletteName.Text=(_palette.SelectedItem as ColorPalette)?.Name??"";RefreshWeapons(c);}RefreshTargets();_loading=false;}
    private void RefreshTargets()
    {
        _loading=true;if(Current is { } c&&ActivePalette is { } p){int tab=_layerTabs.SelectedIndex;RenderTargetCards(_characterCards,tab==0?c.Targets.Where(t=>(t.OwnerObjectId??c.ObjectId)==c.ObjectId):[],tab==0?p:null);RenderTargetCards(_weaponCards,tab==1?c.Targets.Where(t=>{int owner=t.OwnerObjectId??c.ObjectId;return owner!=c.ObjectId&&WeaponCatalog.TryFromRuntimeObjectId(owner,out _);}):[],tab==1?p:null);RenderTargetCards(_auxiliaryCards,tab==2?c.Targets.Where(t=>{int owner=t.OwnerObjectId??c.ObjectId;return owner!=c.ObjectId&&!WeaponCatalog.TryFromRuntimeObjectId(owner,out _);}):[],tab==2?p:null);}else{RenderTargetCards(_characterCards,[],null);RenderTargetCards(_weaponCards,[],null);RenderTargetCards(_auxiliaryCards,[],null);}_loading=false;
    }
    private static TableLayoutPanel NewCardPanel()=>new(){Dock=DockStyle.Fill,AutoScroll=true,ColumnCount=6,Padding=new Padding(4)};
    private void BuildLayerTabs(){if(_layerTabs.TabPages.Count>0)return;var character=new TabPage("Character layers");character.Controls.Add(_characterCards);var weapons=new TabPage("Weapon layers");weapons.Controls.Add(_weaponCards);var auxiliary=new TabPage("Auxiliary candidates");auxiliary.Controls.Add(_auxiliaryCards);_layerTabs.TabPages.AddRange([character,weapons,auxiliary]);_layerTabs.SelectedIndexChanged+=(_,_)=>RefreshTargets();}
    private void RenderTargetCards(TableLayoutPanel cards,IEnumerable<ColorTarget> targets,ColorPalette? palette)
    {
        cards.SuspendLayout();cards.Controls.Clear();cards.RowStyles.Clear();for(int i=0;i<6;i++){if(cards.ColumnStyles.Count<=i)cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/6));else cards.ColumnStyles[i]=new ColumnStyle(SizeType.Percent,100f/6);}var list=targets.ToList();if(palette is not null){for(int index=0;index<list.Count;index++)cards.Controls.Add(BuildTargetCard(list[index],palette),index%6,index/6);}cards.RowCount=Math.Max(1,(list.Count+5)/6);for(int i=0;i<cards.RowCount;i++)cards.RowStyles.Add(new RowStyle(SizeType.Absolute,245));cards.ResumeLayout();
    }
    private Control BuildTargetCard(ColorTarget target,ColorPalette palette)
    {
        bool selected=ReferenceEquals(target,_selectedTarget);var card=new Panel{Dock=DockStyle.Fill,Margin=new Padding(5),Padding=new Padding(7),BorderStyle=BorderStyle.FixedSingle,BackColor=selected?Color.FromArgb(224,240,255):Color.White,Tag=target};
        var layout=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=6,ColumnCount=2};layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,28));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,82));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,30));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,24));layout.RowStyles.Add(new RowStyle(SizeType.Absolute,34));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        var enabled=new CheckBox{Text="Enabled",Checked=target.Enabled,AutoSize=true};enabled.CheckedChanged+=(_,_)=>target.Enabled=enabled.Checked;
        var safety=new Button{Text=SafetyText(target.Safety),Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,BackColor=SafetyColor(target.Safety),Font=new Font(Font.FontFamily,8,FontStyle.Bold)};safety.Click+=(_,_)=>{target.Safety=target.Safety switch{TargetSafety.Untested=>TargetSafety.Confirmed,TargetSafety.Confirmed=>TargetSafety.Unsafe,_=>TargetSafety.Untested};RefreshTargets();};_tips.SetToolTip(safety,"Click to cycle Untested → Confirmed → Unsafe. Unsafe targets are never written by the runtime.");
        string value=palette.Colors.GetValueOrDefault(target.Id,"#FFFFFF");Color swatchColor=ColorTranslator.FromHtml(value);var swatch=new Button{Text=value,Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,BackColor=swatchColor,ForeColor=(swatchColor.R*299+swatchColor.G*587+swatchColor.B*114)/1000>140?Color.Black:Color.White,Font=new Font(Font.FontFamily,10,FontStyle.Bold)};swatch.Click+=(_,_)=>PickTargetColor(target);_tips.SetToolTip(swatch,"Click the swatch to change this layer's RGB in the active palette.");
        var name=new TextBox{Text=target.Label,Dock=DockStyle.Fill,BorderStyle=BorderStyle.FixedSingle};name.TextChanged+=(_,_)=>target.Label=name.Text;
        int owner=target.OwnerObjectId??Current?.ObjectId??0;string ownerText=owner==Current?.ObjectId?Current.CharacterCode:Current?.PlausibleWeapons.FirstOrDefault(x=>x.ObjectId==owner)?.Code??$"Aux 0x{owner:X}";var rva=new Label{Text=$"{ownerText}  •  {target.VtableHex}",Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter,Font=new Font(FontFamily.GenericMonospace,8,FontStyle.Bold)};
        var effects=new Label{Text=target.ObservedEffectIds.Count==0?"Effects: none yet":$"Effects: {target.ObservedEffects}",Dock=DockStyle.Fill,AutoEllipsis=true};_tips.SetToolTip(effects,$"Observed effect IDs: {target.ObservedEffects}");
        var captures=new Label{Text=target.ObservedCaptures.Count==0?"No named captures":$"Captures: {string.Join(", ",target.ObservedCaptures)}",Dock=DockStyle.Fill,AutoEllipsis=true,ForeColor=Color.DimGray};_tips.SetToolTip(captures,string.Join(Environment.NewLine,target.ObservedCaptures));
        layout.Controls.Add(enabled,0,0);layout.Controls.Add(safety,1,0);layout.Controls.Add(swatch,0,1);layout.SetColumnSpan(swatch,2);layout.Controls.Add(name,0,2);layout.SetColumnSpan(name,2);layout.Controls.Add(rva,0,3);layout.SetColumnSpan(rva,2);layout.Controls.Add(effects,0,4);layout.SetColumnSpan(effects,2);layout.Controls.Add(captures,0,5);layout.SetColumnSpan(captures,2);card.Controls.Add(layout);
        card.Click+=(_,_)=>SelectTarget(target);layout.Click+=(_,_)=>SelectTarget(target);return card;
    }
    private void SelectTarget(ColorTarget target){_selectedTarget=target;RefreshTargets();}
    private void PickTargetColor(ColorTarget target){if(ActivePalette is not { } p)return;string old=p.Colors.GetValueOrDefault(target.Id,"#FFFFFF");using var d=new ColorDialog{FullOpen=true,Color=ColorTranslator.FromHtml(old)};if(d.ShowDialog(this)!=DialogResult.OK)return;p.Colors[target.Id]=$"#{d.Color.R:X2}{d.Color.G:X2}{d.Color.B:X2}";_selectedTarget=target;RefreshTargets();}
    private static string SafetyText(TargetSafety safety)=>safety switch{TargetSafety.Confirmed=>"✓ Tested",TargetSafety.Unsafe=>"⚠ Unsafe",_=>"? Untested"};
    private static Color SafetyColor(TargetSafety safety)=>safety switch{TargetSafety.Confirmed=>Color.PaleGreen,TargetSafety.Unsafe=>Color.LightCoral,_=>Color.Khaki};

    private void AddCharacter(){var entry=CharacterCatalog.Entries.First(x=>x.Code=="PL2600");var c=new CharacterColorProfile{Name=$"{entry.Name} VFX Colors",CharacterCode=entry.Code,ObjectId=entry.ObjectId};_characters.Add(c);_characterProfiles.SelectedItem=c;}
    private void RemoveCharacter(){if(Current is { } c)_characters.Remove(c);}
    private void AddPalette(){if(Current is not { } c)return;var p=new ColorPalette{Name=$"Palette {c.Palettes.Count+1}"};foreach(var t in c.Targets)p.Colors[t.Id]="#FFFFFF";c.Palettes.Add(p);c.ActivePaletteId=p.Id;LoadCharacterProfile();}
    private void DuplicatePalette(){if(Current is not { } c||ActivePalette is not { } source)return;var p=new ColorPalette{Name=source.Name+" copy",Colors=new(source.Colors)};c.Palettes.Add(p);c.ActivePaletteId=p.Id;LoadCharacterProfile();}
    private void DeletePalette(){if(Current is not { } c||ActivePalette is not { } p||c.Palettes.Count<=1)return;c.Palettes.Remove(p);c.ActivePaletteId=c.Palettes[0].Id;LoadCharacterProfile();}
    private void RemoveTarget(){if(Current is not { } c||_selectedTarget is not { } t)return;c.Targets.Remove(t);foreach(var p in c.Palettes)p.Colors.Remove(t.Id);_selectedTarget=null;RefreshTargets();}

    private void MergeCapture()
    {
        if(_discoveryCharacter.SelectedItem is not CharacterEntry entry)return;CharacterColorProfile c=Current is { } selected&&selected.ObjectId==entry.ObjectId?selected:new CharacterColorProfile{Name=$"{entry.Name} VFX Colors",CharacterCode=entry.Code,ObjectId=entry.ObjectId};if(!_characters.Contains(c))_characters.Add(c);ColorPalette palette=c.Palettes.FirstOrDefault(x=>x.Id==c.ActivePaletteId)??c.Palettes[0];string capture=string.IsNullOrWhiteSpace(_captureName.Text)?$"Capture {DateTime.Now:yyyy-MM-dd HH:mm}":_captureName.Text.Trim();string[] colors=["#FF1744","#00E5FF","#76FF03","#FFEA00","#D500F9","#FF9100","#00BFA5","#651FFF"];
        int added=0;foreach(var group in _findings.Where(x=>x.ObjectId==c.ObjectId).GroupBy(x=>x.VtableRva)){ColorTarget? target=c.Targets.FirstOrDefault(x=>(x.OwnerObjectId??c.ObjectId)==c.ObjectId&&x.VtableRva==group.Key);if(target is null){target=new ColorTarget{Label=$"RGB layer 0x{group.Key:X}",OwnerObjectId=c.ObjectId,VtableRva=group.Key,Enabled=false};c.Targets.Add(target);foreach(var p in c.Palettes)p.Colors[target.Id]=colors[added++%colors.Length];}foreach(int id in group.Select(x=>x.EffectId).Distinct())if(!target.ObservedEffectIds.Contains(id))target.ObservedEffectIds.Add(id);if(!target.ObservedCaptures.Contains(capture))target.ObservedCaptures.Add(capture);target.ObservedEffectIds.Sort();}_characterProfiles.SelectedItem=c;RefreshTargets();_runtime.Text=$"Merged {entry.Name} capture '{capture}': {added} new target(s), existing target evidence updated.";
    }
    private void FindWeaponsAndMerge()
    {
        if(_discoveryCharacter.SelectedItem is not CharacterEntry entry)return;CharacterColorProfile c=Current is { } selected&&selected.ObjectId==entry.ObjectId?selected:new CharacterColorProfile{Name=$"{entry.Name} VFX Colors",CharacterCode=entry.Code,ObjectId=entry.ObjectId};if(!_characters.Contains(c))_characters.Add(c);string capture=string.IsNullOrWhiteSpace(_captureName.Text)?"Global WP discovery":_captureName.Text.Trim();string[] colors=["#FF1744","#00E5FF","#76FF03","#FFEA00","#D500F9","#FF9100","#00BFA5","#651FFF"];
        HashSet<int> expected=WeaponCatalog.ForCharacter(entry.Code).Select(x=>x.RuntimeObjectId).ToHashSet();int weaponsAdded=0,layersAdded=0;foreach(var ownerGroup in _findings.Where(x=>expected.Contains(x.ObjectId)&&x.CaptureSamples>0).GroupBy(x=>x.ObjectId).OrderByDescending(g=>g.Sum(x=>x.CaptureSamples)))
        {
            int ownerId=ownerGroup.Key;WeaponSource? weapon=c.PlausibleWeapons.FirstOrDefault(x=>x.ObjectId==ownerId);if(weapon is null){bool skillOnly=ownerGroup.All(x=>x.BaselineSamples==0);weapon=new WeaponSource{ObjectId=ownerId,Label=skillOnly?"Skill-correlated WP candidate":"WP candidate also active while idle"};c.PlausibleWeapons.Add(weapon);weaponsAdded++;}foreach(int effect in ownerGroup.Select(x=>x.EffectId).Distinct())if(!weapon.ObservedEffectIds.Contains(effect))weapon.ObservedEffectIds.Add(effect);if(!weapon.ObservedCaptures.Contains(capture))weapon.ObservedCaptures.Add(capture);
            foreach(var layerGroup in ownerGroup.GroupBy(x=>x.VtableRva)){ColorTarget? target=c.Targets.FirstOrDefault(x=>(x.OwnerObjectId??c.ObjectId)==ownerId&&x.VtableRva==layerGroup.Key);if(target is null){target=new ColorTarget{Label=$"{weapon.Code} RGB layer {layerGroup.First().VtableHex}",OwnerObjectId=ownerId,VtableRva=layerGroup.Key,Enabled=false};c.Targets.Add(target);foreach(var p in c.Palettes)p.Colors[target.Id]=colors[layersAdded++%colors.Length];}foreach(int effect in layerGroup.Select(x=>x.EffectId).Distinct())if(!target.ObservedEffectIds.Contains(effect))target.ObservedEffectIds.Add(effect);if(!target.ObservedCaptures.Contains(capture))target.ObservedCaptures.Add(capture);target.ObservedEffectIds.Sort();}
        }
        _characterProfiles.SelectedItem=c;RefreshWeapons(c);RefreshTargets();_runtime.Text=$"WP discovery for {entry.Name}: checked {expected.Count} catalogued EST weapon owner(s), found {weaponsAdded} new active weapon(s), added {layersAdded} RGB layer(s).";
    }
    private int MergeAuxiliaryCandidates()
    {
        if(_discoveryCharacter.SelectedItem is not CharacterEntry entry)return 0;CharacterColorProfile c=Current is { } selected&&selected.ObjectId==entry.ObjectId?selected:new CharacterColorProfile{Name=$"{entry.Name} VFX Colors",CharacterCode=entry.Code,ObjectId=entry.ObjectId};if(!_characters.Contains(c))_characters.Add(c);string capture=string.IsNullOrWhiteSpace(_captureName.Text)?$"Capture {DateTime.Now:yyyy-MM-dd HH:mm}":_captureName.Text.Trim();HashSet<int> weaponOwners=WeaponCatalog.ForCharacter(entry.Code).Select(x=>x.RuntimeObjectId).ToHashSet();string[] colors=["#FF1744","#00E5FF","#76FF03","#FFEA00","#D500F9","#FF9100","#00BFA5","#651FFF"];int added=0;
        foreach(var ownerGroup in _findings.Where(x=>x.ObjectId!=c.ObjectId&&!weaponOwners.Contains(x.ObjectId)&&x.CaptureSamples>0).GroupBy(x=>x.ObjectId))
        {
            WeaponSource? source=c.PlausibleWeapons.FirstOrDefault(x=>x.ObjectId==ownerGroup.Key);if(source is null){source=new WeaponSource{ObjectId=ownerGroup.Key,Label="Auxiliary candidate"};c.PlausibleWeapons.Add(source);}foreach(int effect in ownerGroup.Select(x=>x.EffectId).Distinct())if(!source.ObservedEffectIds.Contains(effect))source.ObservedEffectIds.Add(effect);if(!source.ObservedCaptures.Contains(capture))source.ObservedCaptures.Add(capture);
            foreach(var layerGroup in ownerGroup.GroupBy(x=>x.VtableRva)){ColorTarget? target=c.Targets.FirstOrDefault(x=>(x.OwnerObjectId??c.ObjectId)==ownerGroup.Key&&x.VtableRva==layerGroup.Key);if(target is null){target=new ColorTarget{Label=$"Auxiliary 0x{ownerGroup.Key:X} RGB layer {layerGroup.First().VtableHex}",OwnerObjectId=ownerGroup.Key,VtableRva=layerGroup.Key,Enabled=false,Safety=TargetSafety.Untested};c.Targets.Add(target);foreach(var palette in c.Palettes)palette.Colors[target.Id]=colors[added++%colors.Length];}foreach(int effect in layerGroup.Select(x=>x.EffectId).Distinct())if(!target.ObservedEffectIds.Contains(effect))target.ObservedEffectIds.Add(effect);if(!target.ObservedCaptures.Contains(capture))target.ObservedCaptures.Add(capture);target.ObservedEffectIds.Sort();}
        }
        _characterProfiles.SelectedItem=c;RefreshWeapons(c);RefreshTargets();return added;
    }
    private void RefreshWeapons(CharacterColorProfile c){object? selected=(_weapons.SelectedItem as WeaponSource)?.ObjectId;_weapons.Items.Clear();foreach(var weapon in c.PlausibleWeapons.OrderBy(x=>x.Code))_weapons.Items.Add(weapon);if(selected is int id){for(int i=0;i<_weapons.Items.Count;i++)if((_weapons.Items[i] as WeaponSource)?.ObjectId==id){_weapons.SelectedIndex=i;break;}}}
    private void ConfirmWeapon(){if(Current is not { } c||_weapons.SelectedItem is not WeaponSource weapon)return;weapon.Confirmed=!weapon.Confirmed;RefreshWeapons(c);RefreshTargets();}
    private void RemoveWeapon()
    {
        if(Current is not { } c||_weapons.SelectedItem is not WeaponSource weapon)return;if(MessageBox.Show(this,$"Remove {weapon.Code} and all of its RGB layers from {c.Name}?","Remove plausible weapon",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;var targets=c.Targets.Where(x=>(x.OwnerObjectId??c.ObjectId)==weapon.ObjectId).ToList();foreach(var target in targets){c.Targets.Remove(target);foreach(var palette in c.Palettes)palette.Colors.Remove(target.Id);}c.PlausibleWeapons.Remove(weapon);_selectedTarget=null;RefreshWeapons(c);RefreshTargets();
    }
    private void AttachSelectedAuxiliary()
    {
        if(_discovery.CurrentRow?.DataBoundItem is not DiscoveryFinding finding||_discoveryCharacter.SelectedItem is not CharacterEntry entry)return;CharacterColorProfile c=_characters.FirstOrDefault(x=>x.ObjectId==entry.ObjectId)??new CharacterColorProfile{Name=$"{entry.Name} VFX Colors",CharacterCode=entry.Code,ObjectId=entry.ObjectId};if(!_characters.Contains(c))_characters.Add(c);ColorTarget? target=c.Targets.FirstOrDefault(x=>(x.OwnerObjectId??c.ObjectId)==finding.ObjectId&&x.VtableRva==finding.VtableRva);if(target is null){target=new ColorTarget{Label=$"Auxiliary 0x{finding.ObjectId:X} / {finding.VtableHex}",OwnerObjectId=finding.ObjectId,VtableRva=finding.VtableRva,Enabled=false};c.Targets.Add(target);foreach(var p in c.Palettes)p.Colors[target.Id]="#FF00FF";}if(!target.ObservedEffectIds.Contains(finding.EffectId))target.ObservedEffectIds.Add(finding.EffectId);string capture=string.IsNullOrWhiteSpace(_captureName.Text)?"Scoped capture":_captureName.Text.Trim();if(!target.ObservedCaptures.Contains(capture))target.ObservedCaptures.Add(capture);_characterProfiles.SelectedItem=c;_selectedTarget=target;RefreshTargets();_runtime.Text=$"Attached auxiliary owner 0x{finding.ObjectId:X}, RVA {finding.VtableHex}, to {entry.Name}. It remains disabled until tested.";
    }
    private void ResyncVtables()
    {
        if(Current is not { } c){MessageBox.Show(this,"Select a character profile first.","Resync",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
        if(_findings.Count==0){MessageBox.Show(this,"No discovery findings loaded. Run a capture first, then resync.","Resync",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
        var findingsByVtable=new Dictionary<long,HashSet<int>>();
        foreach(var f in _findings.Where(x=>x.ObjectId==c.ObjectId||c.PlausibleWeapons.Any(w=>w.ObjectId==x.ObjectId)))
        {
            if(!findingsByVtable.TryGetValue(f.VtableRva,out var set)){set=[];findingsByVtable[f.VtableRva]=set;}
            set.Add(f.EffectId);
        }
        int skipped=0;var log=new System.Text.StringBuilder();var unmatched=new List<string>();
        var staleTargets=new List<(ColorTarget Target,HashSet<int> Effects)>();
        foreach(var target in c.Targets.Where(t=>t.ObservedEffectIds.Count>0))
        {
            if(findingsByVtable.ContainsKey(target.VtableRva)){skipped++;continue;}
            staleTargets.Add((target,new HashSet<int>(target.ObservedEffectIds)));
        }
        if(staleTargets.Count==0){MessageBox.Show(this,$"No vtable updates needed. {skipped} target(s) already match current findings.","Resync complete",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
        var candidates=new List<(ColorTarget Target,long NewRva,int Overlap,int TargetCount,int FindingCount)>();
        foreach(var(target,effects) in staleTargets)
        {
            foreach(var(rva,fxSet) in findingsByVtable)
            {
                int overlap=fxSet.Count(e=>effects.Contains(e));
                if(overlap>0)candidates.Add((target,rva,overlap,effects.Count,fxSet.Count));
            }
        }
        candidates.Sort((a,b)=>{int cmp=b.Overlap.CompareTo(a.Overlap);if(cmp!=0)return cmp;float ra=(float)a.Overlap/Math.Max(a.TargetCount,a.FindingCount),rb=(float)b.Overlap/Math.Max(b.TargetCount,b.FindingCount);return rb.CompareTo(ra);});
        var claimedRvas=new HashSet<long>();var resolvedTargets=new HashSet<ColorTarget>();
        foreach(var(target,newRva,overlap,tCount,_) in candidates)
        {
            if(resolvedTargets.Contains(target)||claimedRvas.Contains(newRva))continue;
            long oldRva=target.VtableRva;target.VtableRva=newRva;
            claimedRvas.Add(newRva);resolvedTargets.Add(target);
            log.AppendLine($"  {target.Label}: 0x{oldRva:X} → 0x{newRva:X} ({overlap}/{tCount} effectIds matched)");
        }
        foreach(var(target,_) in staleTargets.Where(x=>!resolvedTargets.Contains(x.Target)))
            unmatched.Add($"  {target.Label} (0x{target.VtableRva:X}) — no matching new vtable found");
        int updated=resolvedTargets.Count;
        if(updated==0){MessageBox.Show(this,$"Could not match any stale targets to new vtables.\n\n{string.Join("\n",unmatched)}","Resync failed",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
        string summary=$"Updated {updated} vtable RVA(s), {skipped} already current.\n\n{log}";
        if(unmatched.Count>0)summary+=$"\nUnmatched ({unmatched.Count}):\n{string.Join("\n",unmatched)}\n";
        RefreshTargets();
        if(MessageBox.Show(this,$"{summary}\nSave now?","Resync complete",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes)Save(false);
    }
    private void ToggleCapture(){if(!_captureRunning){_captureRunning=true;_captureToggle.Text="Stop + review results";DiscoveryCommand("Start");}else{_captureRunning=false;_captureToggle.Text="Start source probe";DiscoveryCommand("Stop");}}
    private void CommitCapture(){if(_discoveryCharacter.SelectedItem is not CharacterEntry entry||Current is not { } current||current.ObjectId!=entry.ObjectId){MessageBox.Show(this,"Select the destination character profile in the left pane before committing this capture. Capture results are never merged automatically.","Choose capture destination",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}MergeCharacterAndWeapons();Save(false);}
    private void MergeCharacterAndWeapons(){MergeCapture();FindWeaponsAndMerge();int auxiliary=MergeAuxiliaryCandidates();if(_discoveryCharacter.SelectedItem is CharacterEntry entry)_runtime.Text=$"Collected {entry.Name}: PL, verified WP, and {auxiliary} new auxiliary candidate layer(s). All new layers start disabled.";}
    private void DiscoveryCommand(string command){if(_profilePath is null||_discoveryCharacter.SelectedItem is not CharacterEntry c)return;try{string dir=Path.GetDirectoryName(_profilePath)!;string path=Path.Combine(dir,"discovery-control.json"),tmp=path+".tmp";List<int> owners=[c.ObjectId,..WeaponCatalog.ForCharacter(c.Code).Select(x=>x.RuntimeObjectId)];File.WriteAllText(tmp,JsonSerializer.Serialize(new DiscoveryControl{Command=command,ObjectId=c.ObjectId,OwnerObjectIds=owners,RawOwnerProbe=command=="Start"},ProfileDocument.JsonOptions));File.Move(tmp,path,true);_discoveryState.Text=command=="Start"?$"Source probe: {c.Code}; all active owners will print to Reloaded on Stop.":$"Discovery: requested {command} for {c.Code}";if(command=="Clear"){_findings.Clear();_captureRunning=false;_captureToggle.Text="Start source probe";}}catch(Exception ex){Error("Discovery control",ex);}}
    private void RefreshDiscovery(){if(_profilePath is null)return;string path=Path.Combine(Path.GetDirectoryName(_profilePath)!,"discovery.json");if(!File.Exists(path))return;try{var d=JsonSerializer.Deserialize<DiscoveryDocument>(File.ReadAllText(path),ProfileDocument.JsonOptions);if(d is null)return;_discoveryState.Text=$"Discovery: {d.State} — {d.Findings.Count} captured records (review, then commit)";_findings.RaiseListChangedEvents=false;_findings.Clear();foreach(var x in d.Findings)_findings.Add(x);_findings.RaiseListChangedEvents=true;_findings.ResetBindings();}catch{}}
    private void RefreshRuntime(){if(_profilePath is null)return;string path=Path.Combine(Path.GetDirectoryName(_profilePath)!,"runtime-status.json");if(!File.Exists(path))return;try{var s=JsonSerializer.Deserialize<RuntimeStatus>(File.ReadAllText(path),ProfileDocument.JsonOptions);if(s is not null)_runtime.Text=$"Runtime: {s.State} — {s.ActiveProfiles} active RGB target(s). {s.Message}";}catch{}}

    private string LocationSettingsPath=>Path.Combine(AppContext.BaseDirectory,"reloaded-location.json");
    private void OpenInstalled()
    {
        string fallback=Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","profiles.json"));string? configured=null;try{if(File.Exists(LocationSettingsPath))configured=JsonSerializer.Deserialize<EditorLocationSettings>(File.ReadAllText(LocationSettingsPath),ProfileDocument.JsonOptions)?.ReloadedDirectory;}catch{}
        if(!string.IsNullOrWhiteSpace(configured)&&TryGetProfilePath(configured,out string selected))fallback=selected;if(File.Exists(fallback))LoadProfileDocument(fallback);else{_profilePath=fallback;AddCharacter();}
    }
    private void SelectReloadedFolder()
    {
        string initial=_profilePath is null?Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,"..","..","..")):Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(_profilePath)!)!)!;using var dialog=new FolderBrowserDialog{Description="Select your Reloaded II folder (the folder that contains Mods)",InitialDirectory=initial,UseDescriptionForTitle=true};if(dialog.ShowDialog(this)!=DialogResult.OK)return;if(!TryGetProfilePath(dialog.SelectedPath,out string profile)){MessageBox.Show(this,"That folder does not contain Mods\\GBFR.EST.ColorStudio. Install this mod into the selected Reloaded II Mods folder first.","Reloaded folder not found",MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
        try{File.WriteAllText(LocationSettingsPath,JsonSerializer.Serialize(new EditorLocationSettings{ReloadedDirectory=dialog.SelectedPath},ProfileDocument.JsonOptions));LoadProfileDocument(profile);_runtime.Text=$"Using Reloaded II at {dialog.SelectedPath}";}catch(Exception ex){Error("Could not save Reloaded location",ex);}
    }
    private static bool TryGetProfilePath(string reloadedDirectory,out string profilePath){profilePath=Path.Combine(reloadedDirectory,"Mods","GBFR.EST.ColorStudio","profiles.json");return Directory.Exists(Path.GetDirectoryName(profilePath)!);}
    private void LoadProfileDocument(string path){try{ProfileDocument d=ProfileDocument.Load(path);_characters.Clear();if(d.Characters.Count>0)foreach(var c in d.Characters)_characters.Add(c);else MigrateLegacy(d);_profilePath=path;if(_characters.Count==0)AddCharacter();else _characterProfiles.SelectedIndex=0;}catch(Exception ex){Error("Could not open profiles",ex);}}
    private void MigrateLegacy(ProfileDocument d){foreach(var group in d.Profiles.Where(x=>x.VtableRva is not null).GroupBy(x=>(x.CharacterCode,x.ObjectId))){var c=new CharacterColorProfile{Name=$"{group.Key.CharacterCode} migrated VFX Colors",CharacterCode=group.Key.CharacterCode,ObjectId=group.Key.ObjectId};var palette=c.Palettes[0];foreach(var old in group){long rva=old.VtableRva!.Value;var t=c.Targets.FirstOrDefault(x=>x.VtableRva==rva);if(t is null){t=new ColorTarget{Label=old.Name,OwnerObjectId=group.Key.ObjectId,VtableRva=rva,Enabled=old.Enabled,Safety=TargetSafety.Untested};c.Targets.Add(t);}if(old.EffectId is int id&&!t.ObservedEffectIds.Contains(id))t.ObservedEffectIds.Add(id);palette.Colors[t.Id]=old.PrimaryColor;}_characters.Add(c);}}
    private ProfileDocument Document()=>new(){Characters=_characters.ToList()};
    private void Save(bool live){if(_profilePath is null)return;try{Document().Save(_profilePath);_runtime.Text=live?"Saved; waiting for Reloaded to apply the active palettes…":"Saved profiles.json.";}catch(Exception ex){Error("Could not save",ex);}}
    private void ExportProfile(){if(Current is not { } c)return;using var d=new SaveFileDialog{FileName=$"{c.CharacterCode}-{Safe(c.Name)}.json",Filter="Color Studio character profile|*.json"};if(d.ShowDialog(this)!=DialogResult.OK)return;try{new ProfileDocument{Characters=[c]}.Save(d.FileName);}catch(Exception ex){Error("Could not export",ex);}}
    private void ImportProfile(){using var dialog=new OpenFileDialog{Filter="Color Studio character profile|*.json|JSON|*.json"};if(dialog.ShowDialog(this)!=DialogResult.OK)return;try{var d=ProfileDocument.Load(dialog.FileName);bool mismatch=!string.Equals(d.GameBuild.ExecutableSha256,new GameBuildInfo().ExecutableSha256,StringComparison.OrdinalIgnoreCase);foreach(var c in d.Characters){if(mismatch)foreach(var t in c.Targets)t.Enabled=false;c.Name+=" (imported)";_characters.Add(c);}if(mismatch)MessageBox.Show(this,"The export targets another game executable build. Imported targets were disabled.","Build mismatch",MessageBoxButtons.OK,MessageBoxIcon.Warning);}catch(Exception ex){Error("Could not import",ex);}}
    private void OpenReports(){if(_profilePath is not null)Process.Start(new ProcessStartInfo("explorer.exe",Path.GetDirectoryName(_profilePath)!){UseShellExecute=true});}
    private void Update(Action<CharacterColorProfile> action,bool refresh=false){if(_loading||Current is not { } c)return;action(c);if(refresh)_characterProfiles.Refresh();}
    private static Button Button(string text,Action action){var b=new Button{Text=text,AutoSize=true,Padding=new Padding(7,3,7,3)};b.Click+=(_,_)=>action();return b;}
    private static void Row(TableLayoutPanel p,int row,string l1,Control c1,string l2,Control c2){p.RowStyles.Add(new RowStyle(SizeType.AutoSize));p.Controls.Add(new Label{Text=l1,AutoSize=true,Padding=new Padding(0,7,5,0)},0,row);p.Controls.Add(c1,1,row);p.Controls.Add(new Label{Text=l2,AutoSize=true,Padding=new Padding(8,7,5,0)},2,row);p.Controls.Add(c2,3,row);}
    private static string Safe(string value)=>string.Concat(value.Select(c=>Path.GetInvalidFileNameChars().Contains(c)?'_':c));private void Error(string title,Exception ex)=>MessageBox.Show(this,ex.Message,title,MessageBoxButtons.OK,MessageBoxIcon.Error);
}

internal sealed class EditorLocationSettings { public string ReloadedDirectory { get; set; } = ""; }
