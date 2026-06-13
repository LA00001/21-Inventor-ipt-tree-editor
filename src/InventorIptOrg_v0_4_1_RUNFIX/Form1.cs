// (C) Copyright 2011 by Autodesk, Inc.
//
// Permission to use, copy, modify, and distribute this software
// in object code form for any purpose and without fee is hereby
// granted, provided that the above copyright notice appears in
// all copies and that both that copyright notice and the limited
// warranty and restricted rights notice below appear in all
// supporting documentation.
//
// AUTODESK PROVIDES THIS PROGRAM "AS IS" AND WITH ALL FAULTS.
// AUTODESK SPECIFICALLY DISCLAIMS ANY IMPLIED WARRANTY OF
// MERCHANTABILITY OR FITNESS FOR A PARTICULAR USE. AUTODESK,
// INC. DOES NOT WARRANT THAT THE OPERATION OF THE PROGRAM WILL
// BE UNINTERRUPTED OR ERROR FREE.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Inventor;

namespace InventorIptOrg_v0_4_1_RUNFIX
{
    public partial class Form1 : Form
    {
        private Inventor.Application _invApp;
        private bool _started;

        // These fields MUST stay alive while Inventor is waiting for the user's window selection.
        // If they are local variables, COM events can be garbage-collected and OnSelect will not fire.
        private InteractionEvents _iptWindowInteractionEvents;
        private SelectEvents _iptWindowSelectEvents;
        private bool _iptWindowSelectionRunning;
        private bool _iptWindowSelectionWasHandled;
        private bool _originalShowPromptTooltips;
        private FormWindowState _windowStateBeforeSelection;

        public Form1()
        {
            using (AppLogger.Scope("Form1"))
            {
            InitializeComponent();
            this.Text = AppBuild.WindowTitle;
            AppLogger.Log("FORM_CONSTRUCTOR", nameof(Form1), "WindowTitle=" + this.Text + "; LogFilePath=" + AppLogger.LogFilePath);
            UpdateIptGroupListCaption();
            UpdateIptFeatureListCaption();
            UpdateIptBrowserTreeCaption();

            try
            {
                _invApp = (Inventor.Application)Marshal.GetActiveObject("Inventor.Application");
            }
            catch (Exception)
            {
                try
                {
                    Type oInvAppType = Type.GetTypeFromProgID("Inventor.Application");

                    _invApp = (Inventor.Application)Activator.CreateInstance(oInvAppType);
                    _invApp.Visible = true;

                    // Note: if you shut down the Inventor session that was started
                    // this way there is still an Inventor.exe running. We use this
                    // Boolean to test whether or not the Inventor App will need to be shut down.
                    _started = true;
                }
                catch (Exception ex2)
                {
                    LoggedMessageBox.Show(ex2.ToString());
                    LoggedMessageBox.Show("Unable to get or start Inventor");
                }
            }
        
            }}

        private void Form1_FormClosed(object sender, FormClosedEventArgs e)
        {
            using (AppLogger.Scope("Form1_FormClosed"))
            {
            StopIptWindowSelection(false);

            if (_started && _invApp != null)
            {
                _invApp.Quit();
            }

            _invApp = null;
        
            }}

        // ============================================================
        // .iam TAB
        // Original Lesson 5 code: works with assembly components.
        // ============================================================
        private void Button1_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("Button1_Click"))
            {
            if (!TryGetActiveAssemblyDocument(out AssemblyDocument asmDoc))
            {
                return;
            }

            if (asmDoc.SelectSet.Count == 0)
            {
                LoggedMessageBox.Show("Need to select a Part or Sub Assembly");
                return;
            }

            SelectSet selSet = asmDoc.SelectSet;

            try
            {
                foreach (object obj in selSet)
                {
                    ComponentOccurrence compOcc = (ComponentOccurrence)obj;
                    Debug.Print(compOcc.Name);
                    // compOcc.Visible = false;

                    AttributeSets attbSets = compOcc.AttributeSets;

                    // Add the attributes to the ComponentOccurrence.
                    // In VB this was: If Not attbSets.NameIsUsed("myPartGroup") Then
                    if (!AttributeSetNameIsUsed(attbSets, "myPartGroup"))
                    {
                        AttributeSet attbSet = attbSets.Add("myPartGroup");

                        Inventor.Attribute attb = attbSet.Add(
                            "PartGroup1",
                            ValueTypeEnum.kStringType,
                            "Group1");
                    }
                }

                LoggedMessageBox.Show("Selected assembly components were added to group.");
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Is the selected item a Component?");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void Button2_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("Button2_Click"))
            {
            if (!TryGetActiveAssemblyDocument(out AssemblyDocument asmDoc))
            {
                return;
            }

            try
            {
                AttributeManager attbMan = asmDoc.AttributeManager;

                ObjectCollection objsCol = attbMan.FindObjects(
                    "myPartGroup",
                    "PartGroup1",
                    "Group1");

                int count = 0;

                foreach (object obj in objsCol)
                {
                    ComponentOccurrence compOcc = (ComponentOccurrence)obj;

                    // Toggle the visibility of the Component Occurrence.
                    compOcc.Visible = !compOcc.Visible;
                    count++;
                }

                LoggedMessageBox.Show("Assembly components toggled: " + count.ToString());
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem hiding component");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        // ============================================================
        // .ipt TAB
        // Works with part bodies. You can select a face or a body.
        // If a face is selected, the code adds/toggles the whole body of that face.
        // ============================================================
        private void ButtonIptAdd_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptAdd_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            if (partDoc.SelectSet.Count == 0)
            {
                LoggedMessageBox.Show("Select a solid body or a face in the part");
                return;
            }

            try
            {
                int count = 0;

                foreach (object obj in partDoc.SelectSet)
                {
                    SurfaceBody body = GetSurfaceBodyFromSelectedObject(obj);

                    if (body == null)
                    {
                        continue;
                    }

                    AddBodyToGroup(body);
                    AddFeaturesForBodyToGroup(body);
                    count++;
                }

                if (count == 0)
                {
                    LoggedMessageBox.Show("No solid bodies found in the current selection. Select a face or a solid body.");
                    return;
                }

                RefreshIptGroupList(partDoc);
                RefreshIptFeatureList(partDoc);

                LoggedMessageBox.Show("Selected IPT bodies were added to group: " + count.ToString());
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem adding selected IPT bodies to group");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        // New interactive workflow:
        // 1) Press button.
        // 2) User gets a prompt.
        // 3) User drags a window/frame with LMB in Inventor.
        // 4) OnSelect fires after LMB release.
        // 5) We build a RangeBox from the selected visible BODIES only.
        // 6) We scan ALL SurfaceBodies in the .ipt and add every body whose RangeBox intersects that area.
        // Important: do NOT add kPartFaceFilter here. It can return thousands of faces and make selection slow.
        private void ButtonIptAddInsideBox_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptAddInsideBox_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            if (_iptWindowSelectionRunning)
            {
                LoggedMessageBox.Show("Window selection is already running. Press Esc in Inventor to cancel it.");
                return;
            }

            DialogResult result = LoggedMessageBox.Show(
                "Выберите ТЕЛА рамкой в окне Inventor.\r\n\r\n" +
                "1) Нажмите OK.\r\n" +
                "2) В Inventor зажмите ЛКМ.\r\n" +
                "3) Протяните рамку.\r\n" +
                "4) Отпустите ЛКМ.\r\n\r\n" +
                "После отпускания ЛКМ программа добавит в группу найденные тела, включая внутренние/скрытые по RangeBox.\r\n\r\n" +
                "Оптимизировано: выбираем только SurfaceBody, без граней.",
                "IPT window selection",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Information);

            if (result != DialogResult.OK)
            {
                return;
            }

            try
            {
                partDoc.SelectSet.Clear();

                _iptWindowSelectionWasHandled = false;
                _iptWindowSelectionRunning = true;
                _windowStateBeforeSelection = this.WindowState;

                // Create Inventor's real interactive selection command.
                _iptWindowInteractionEvents = _invApp.CommandManager.CreateInteractionEvents();
                _iptWindowInteractionEvents.InteractionDisabled = false;
                _iptWindowInteractionEvents.StatusBarText = "Выберите рамкой ТЕЛА в .ipt. Отпустите ЛКМ для завершения. Esc - отмена.";
                _iptWindowInteractionEvents.OnTerminate += IptWindowInteractionEvents_OnTerminate;

                _iptWindowSelectEvents = _iptWindowInteractionEvents.SelectEvents;

                // FAST MODE: select only solid/surface bodies.
                // Do NOT add kPartFaceFilter here: on complex models it can return thousands of faces.
                // We only need the visible selected bodies to build a RangeBox, then we scan all bodies ourselves.
                TryAddSelectionFilter(_iptWindowSelectEvents, SelectionFilterEnum.kPartBodyFilter);

                // This is the key Inventor API flag that enables drag-window selection.
                _iptWindowSelectEvents.WindowSelectEnabled = true;

                // Do not force single select. Window-select can return several entities.
                try
                {
                    _iptWindowSelectEvents.SingleSelectEnabled = false;
                }
                catch
                {
                    // Some Interop versions may expose this differently; WindowSelectEnabled is the important part.
                }

                // These event handlers are intentionally not empty: without OnSelect/OnPreSelect,
                // some Inventor versions do not highlight/select reliably during InteractionEvents.
                _iptWindowSelectEvents.OnPreSelect += IptWindowSelectEvents_OnPreSelect;
                _iptWindowSelectEvents.OnSelect += IptWindowSelectEvents_OnSelect;

                _originalShowPromptTooltips = _invApp.GeneralOptions.ShowCommandPromptTooltips;
                _invApp.GeneralOptions.ShowCommandPromptTooltips = true;

                // Move our WinForms window away so it does not cover the Inventor view.
                this.WindowState = FormWindowState.Minimized;

                _iptWindowInteractionEvents.Start();
            }
            catch (Exception ex)
            {
                StopIptWindowSelection(true);
                LoggedMessageBox.Show("Problem starting IPT window selection");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void IptWindowSelectEvents_OnPreSelect(
            ref object PreSelectEntity,
            out bool DoHighlight,
            ref ObjectCollection MorePreSelectEntities,
            SelectionDeviceEnum SelectionDevice,
            Inventor.Point ModelPosition,
            Point2d ViewPosition,
            Inventor.View View)
        {
            using (AppLogger.Scope("IptWindowSelectEvents_OnPreSelect"))
            {
            // Fast mode: highlight/select only bodies, not faces.
            // Selecting faces can create thousands of selected entities and becomes slow on large parts.
            DoHighlight = PreSelectEntity is SurfaceBody;
        
            }}

        private void IptWindowSelectEvents_OnSelect(
            ObjectsEnumerator JustSelectedEntities,
            SelectionDeviceEnum SelectionDevice,
            Inventor.Point ModelPosition,
            Point2d ViewPosition,
            Inventor.View View)
        {
            using (AppLogger.Scope("IptWindowSelectEvents_OnSelect"))
            {
            if (!_iptWindowSelectionRunning)
            {
                return;
            }

            try
            {
                if (!TryGetActivePartDocument(out PartDocument partDoc))
                {
                    StopIptWindowSelection(true);
                    return;
                }

                BoxLimits selectionLimits = new BoxLimits();
                HashSet<IntPtr> selectedBodyKeys = new HashSet<IntPtr>();
                int selectedBodyCount = 0;

                // These are only the visible/selectable BODIES returned by Inventor's real window selection.
                // We use them only to define the 3D RangeBox area.
                foreach (object obj in JustSelectedEntities)
                {
                    SurfaceBody selectedBody = obj as SurfaceBody;

                    if (selectedBody == null)
                    {
                        continue;
                    }

                    IntPtr key = GetComIdentityKey(selectedBody);

                    if (key != IntPtr.Zero && selectedBodyKeys.Contains(key))
                    {
                        continue;
                    }

                    if (key != IntPtr.Zero)
                    {
                        selectedBodyKeys.Add(key);
                    }

                    selectionLimits.Include(selectedBody.RangeBox);
                    selectedBodyCount++;
                }

                if (!selectionLimits.HasValue)
                {
                    _iptWindowSelectionWasHandled = true;
                    StopIptWindowSelection(true);
                    LoggedMessageBox.Show("Рамка не захватила ни одного тела. Попробуйте захватить хотя бы одно видимое тело.");
                    return;
                }

                partDoc.SelectSet.Clear();

                int addedCount = 0;
                int selectedInInventorCount = 0;

                foreach (SurfaceBody body in partDoc.ComponentDefinition.SurfaceBodies)
                {
                    if (body == null)
                    {
                        continue;
                    }

                    // Crossing-window behavior: every body whose RangeBox intersects the selected area is included.
                    // If you want only bodies fully inside the area, replace Intersects with Contains.
                    if (!selectionLimits.Intersects(body.RangeBox, 0.001))
                    {
                        continue;
                    }

                    AddBodyToGroup(body);
                    AddFeaturesForBodyToGroup(body);
                    addedCount++;

                    try
                    {
                        partDoc.SelectSet.Select(body);
                        selectedInInventorCount++;
                    }
                    catch
                    {
                        // Invisible/special bodies can be tagged by attributes but may not highlight in the Inventor UI.
                    }
                }

                // No partDoc.Update() here: adding attributes does not need model rebuild, and Update can be slow.
                RefreshIptGroupList(partDoc);
                RefreshIptFeatureList(partDoc);

                _iptWindowSelectionWasHandled = true;
                StopIptWindowSelection(true);

                LoggedMessageBox.Show(
                    "Объекты добавлены в группу.\r\n\r\n" +
                    "Видимых тел, попавших в рамку Inventor: " + selectedBodyCount.ToString() + "\r\n" +
                    "Всего тел добавлено по RangeBox, включая внутренние/скрытые: " + addedCount.ToString() + "\r\n" +
                    "Также выделено в UI Inventor: " + selectedInInventorCount.ToString());
            }
            catch (Exception ex)
            {
                _iptWindowSelectionWasHandled = true;
                StopIptWindowSelection(true);
                LoggedMessageBox.Show("Problem processing IPT window selection");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void IptWindowInteractionEvents_OnTerminate()
        {
            using (AppLogger.Scope("IptWindowInteractionEvents_OnTerminate"))
            {
            bool showCancelMessage = _iptWindowSelectionRunning && !_iptWindowSelectionWasHandled;

            CleanupIptWindowSelection(true);

            if (showCancelMessage)
            {
                LoggedMessageBox.Show("Выделение рамкой отменено.");
            }
        
            }}

        private void StopIptWindowSelection(bool restoreForm)
        {
            using (AppLogger.Scope("StopIptWindowSelection"))
            {
            if (_iptWindowInteractionEvents != null)
            {
                try
                {
                    _iptWindowInteractionEvents.Stop();
                }
                catch
                {
                    CleanupIptWindowSelection(restoreForm);
                }
            }
            else
            {
                CleanupIptWindowSelection(restoreForm);
            }
        
            }}

        private void CleanupIptWindowSelection(bool restoreForm)
        {
            using (AppLogger.Scope("CleanupIptWindowSelection"))
            {
            try
            {
                if (_invApp != null)
                {
                    _invApp.GeneralOptions.ShowCommandPromptTooltips = _originalShowPromptTooltips;
                }
            }
            catch
            {
            }

            if (_iptWindowSelectEvents != null)
            {
                try { _iptWindowSelectEvents.OnPreSelect -= IptWindowSelectEvents_OnPreSelect; } catch { }
                try { _iptWindowSelectEvents.OnSelect -= IptWindowSelectEvents_OnSelect; } catch { }
            }

            if (_iptWindowInteractionEvents != null)
            {
                try { _iptWindowInteractionEvents.OnTerminate -= IptWindowInteractionEvents_OnTerminate; } catch { }
            }

            _iptWindowSelectEvents = null;
            _iptWindowInteractionEvents = null;
            _iptWindowSelectionRunning = false;

            if (restoreForm)
            {
                RunOnUiThread(RestoreFormAfterSelection);
            }
        
            }}

        private void RestoreFormAfterSelection()
        {
            using (AppLogger.Scope("RestoreFormAfterSelection"))
            {
            if (this.IsDisposed)
            {
                return;
            }

            try
            {
                this.WindowState = _windowStateBeforeSelection;
                this.Activate();
            }
            catch
            {
            }
        
            }}

        private void RunOnUiThread(Action action)
        {
            using (AppLogger.Scope("RunOnUiThread"))
            {
            if (action == null || this.IsDisposed)
            {
                return;
            }

            try
            {
                if (this.InvokeRequired)
                {
                    this.BeginInvoke(action);
                    return;
                }

                action();
            }
            catch
            {
                // The form can be closing while Inventor COM events are still terminating.
            }
        
            }}

        private void ButtonIptToggle_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptToggle_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            try
            {
                AttributeManager attbMan = partDoc.AttributeManager;

                ObjectCollection objsCol = attbMan.FindObjects(
                    "myBodyGroup",
                    "BodyGroup1",
                    "Group1");

                int count = 0;

                foreach (object obj in objsCol)
                {
                    SurfaceBody body = obj as SurfaceBody;

                    if (body == null)
                    {
                        continue;
                    }

                    // Toggle the visibility of the SurfaceBody in a Part document.
                    body.Visible = !body.Visible;
                    count++;
                }

                partDoc.Update();
                RefreshIptGroupList(partDoc);
                RefreshIptFeatureList(partDoc);

                LoggedMessageBox.Show("IPT bodies toggled: " + count.ToString());
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem hiding/showing IPT bodies");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private bool TryGetActivePartDocument(out PartDocument partDoc)
        {
            using (AppLogger.Scope("TryGetActivePartDocument"))
            {
            partDoc = null;

            if (_invApp == null)
            {
                LoggedMessageBox.Show("Unable to get or start Inventor");
                return false;
            }

            if (_invApp.Documents.Count == 0)
            {
                LoggedMessageBox.Show("Need to open a Part document");
                return false;
            }

            if (_invApp.ActiveDocument.DocumentType != DocumentTypeEnum.kPartDocumentObject)
            {
                LoggedMessageBox.Show("Need to have a Part document active (.ipt)");
                return false;
            }

            partDoc = (PartDocument)_invApp.ActiveDocument;
            return true;
        
            }}

        private bool TryGetActiveAssemblyDocument(out AssemblyDocument asmDoc)
        {
            using (AppLogger.Scope("TryGetActiveAssemblyDocument"))
            {
            asmDoc = null;

            if (_invApp == null)
            {
                LoggedMessageBox.Show("Unable to get or start Inventor");
                return false;
            }

            if (_invApp.Documents.Count == 0)
            {
                LoggedMessageBox.Show("Need to open an Assembly document");
                return false;
            }

            if (_invApp.ActiveDocument.DocumentType != DocumentTypeEnum.kAssemblyDocumentObject)
            {
                LoggedMessageBox.Show("Need to have an Assembly document active");
                return false;
            }

            asmDoc = (AssemblyDocument)_invApp.ActiveDocument;
            return true;
        
            }}

        private static void TryAddSelectionFilter(SelectEvents selectEvents, SelectionFilterEnum filter)
        {
            using (AppLogger.Scope("TryAddSelectionFilter"))
            {
            try
            {
                selectEvents.AddSelectionFilter(filter);
            }
            catch
            {
                // Keep going. Different Inventor/Interop versions can behave differently with some filters.
            }
        
            }}

        private static bool AddBodyToGroup(SurfaceBody body)
        {
            using (AppLogger.Scope("AddBodyToGroup"))
            {
            AttributeSets attbSets = body.AttributeSets;

            if (AttributeSetNameIsUsed(attbSets, "myBodyGroup"))
            {
                return false;
            }

            AttributeSet attbSet = attbSets.Add("myBodyGroup");

            Inventor.Attribute attb = attbSet.Add(
                "BodyGroup1",
                ValueTypeEnum.kStringType,
                "Group1");

            return true;
        
            }}

        private static bool RemoveBodyFromGroup(SurfaceBody body)
        {
            using (AppLogger.Scope("RemoveBodyFromGroup"))
            {
            if (body == null)
            {
                return false;
            }

            AttributeSets attbSets = body.AttributeSets;

            if (!AttributeSetNameIsUsed(attbSets, "myBodyGroup"))
            {
                return false;
            }

            try
            {
                dynamic sets = attbSets;
                AttributeSet attbSet = sets.Item("myBodyGroup");
                attbSet.Delete();
                return true;
            }
            catch
            {
                try
                {
                    // Fallback for Interop versions where Item is exposed as an indexer.
                    dynamic sets = attbSets;
                    AttributeSet attbSet = sets["myBodyGroup"];
                    attbSet.Delete();
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        
            }}

        private void RefreshIptGroupList(PartDocument partDoc)
        {
            using (AppLogger.Scope("RefreshIptGroupList"))
            {
            if (partDoc == null || this.IsDisposed)
            {
                return;
            }

            // Inventor InteractionEvents can call OnSelect from a COM thread that is not
            // the WinForms UI thread. All ListBox/Label changes must therefore be marshaled
            // back to the form thread, otherwise WinForms raises InvalidOperationException.
            if (this.InvokeRequired)
            {
                RunOnUiThread(delegate { RefreshIptGroupList(partDoc); });
                return;
            }

            bool beginUpdateStarted = false;

            try
            {
                listBoxIptBodies.BeginUpdate();
                beginUpdateStarted = true;
                listBoxIptBodies.Items.Clear();

                AttributeManager attbMan = partDoc.AttributeManager;
                ObjectCollection objsCol = attbMan.FindObjects(
                    "myBodyGroup",
                    "BodyGroup1",
                    "Group1");

                HashSet<IntPtr> bodyKeys = new HashSet<IntPtr>();
                int index = 1;

                foreach (object obj in objsCol)
                {
                    SurfaceBody body = obj as SurfaceBody;

                    if (body == null)
                    {
                        continue;
                    }

                    IntPtr key = GetComIdentityKey(body);

                    if (key != IntPtr.Zero && bodyKeys.Contains(key))
                    {
                        continue;
                    }

                    if (key != IntPtr.Zero)
                    {
                        bodyKeys.Add(key);
                    }

                    listBoxIptBodies.Items.Add(new BodyListItem(body, GetBodyDisplayName(body, index), key));
                    index++;
                }
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem refreshing IPT body list");
                LoggedMessageBox.Show(ex.ToString());
            }
            finally
            {
                if (beginUpdateStarted)
                {
                    listBoxIptBodies.EndUpdate();
                }

                UpdateIptGroupListCaption();
            }
        
            }}

        private void UpdateIptGroupListCaption()
        {
            using (AppLogger.Scope("UpdateIptGroupListCaption"))
            {
            if (this.IsDisposed)
            {
                return;
            }

            if (this.InvokeRequired)
            {
                RunOnUiThread(UpdateIptGroupListCaption);
                return;
            }

            labelIptGroupList.Text = "Bodies in current group / список тел в группе: " + listBoxIptBodies.Items.Count.ToString();
        
            }}

        private static string GetBodyDisplayName(SurfaceBody body, int index)
        {
            using (AppLogger.Scope("GetBodyDisplayName"))
            {
            string name = null;

            try
            {
                dynamic dynBody = body;
                name = dynBody.Name as string;
            }
            catch
            {
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = "SurfaceBody";
            }

            string visibilityText = string.Empty;

            try
            {
                visibilityText = body.Visible ? "" : " [hidden]";
            }
            catch
            {
            }

            return index.ToString("000") + " - " + name + visibilityText;
        
            }}

        private void ButtonIptClearList_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptClearList_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            DialogResult result = LoggedMessageBox.Show(
                "Очистить списки и удалить группы myBodyGroup / myFeatureGroup из текущей .ipt?",
                "Clear IPT lists and groups",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);

            if (result != DialogResult.OK)
            {
                return;
            }

            try
            {
                int removedBodyCount = ClearGroupFromPartDocument(partDoc, "myBodyGroup", "BodyGroup1", "Group1");
                int removedFeatureCount = ClearGroupFromPartDocument(partDoc, "myFeatureGroup", "FeatureGroup1", "Group1");

                listBoxIptBodies.Items.Clear();
                listBoxIptFeatures.Items.Clear();
                UpdateIptGroupListCaption();
                UpdateIptFeatureListCaption();

                LoggedMessageBox.Show(
                    "Списки очищены.\r\n\r\n" +
                    "Удалено из группы тел: " + removedBodyCount.ToString() + "\r\n" +
                    "Удалено из группы элементов: " + removedFeatureCount.ToString());
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem clearing IPT lists");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void ButtonIptCopyList_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptCopyList_Click"))
            {
            if (listBoxIptBodies.Items.Count == 0)
            {
                LoggedMessageBox.Show("Список пустой.");
                return;
            }

            StringBuilder sb = new StringBuilder();

            foreach (object obj in listBoxIptBodies.Items)
            {
                sb.AppendLine(obj.ToString());
            }

            Clipboard.SetText(sb.ToString());
            LoggedMessageBox.Show("Список скопирован в буфер обмена: " + listBoxIptBodies.Items.Count.ToString());
        
            }}

        private void ButtonIptCreateBodyFolder_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptCreateBodyFolder_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            if (listBoxIptBodies.Items.Count == 0)
            {
                LoggedMessageBox.Show("Список тел пустой. Сначала добавьте тела рамкой или обычным выделением.");
                return;
            }

            try
            {
                List<object> objectsForFolder = new List<object>();

                foreach (object obj in listBoxIptBodies.Items)
                {
                    BodyListItem item = obj as BodyListItem;

                    if (item != null && item.Body != null)
                    {
                        objectsForFolder.Add(item.Body);
                    }
                }

                CreateBrowserFolderFromObjects(
                    partDoc,
                    objectsForFolder,
                    "Selected_Bodies",
                    "тел");
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem creating browser folder from IPT body list");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void ButtonIptCopyFeatureList_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptCopyFeatureList_Click"))
            {
            if (listBoxIptFeatures.Items.Count == 0)
            {
                LoggedMessageBox.Show("Список элементов пустой.");
                return;
            }

            StringBuilder sb = new StringBuilder();

            foreach (object obj in listBoxIptFeatures.Items)
            {
                sb.AppendLine(obj.ToString());
            }

            Clipboard.SetText(sb.ToString());
            LoggedMessageBox.Show("Список элементов скопирован в буфер обмена: " + listBoxIptFeatures.Items.Count.ToString());
        
            }}

        private void ButtonIptCreateFeatureFolder_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptCreateFeatureFolder_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            if (listBoxIptFeatures.Items.Count == 0)
            {
                LoggedMessageBox.Show("Список элементов пустой. Сначала добавьте тела, чтобы программа нашла связанные элементы.");
                return;
            }

            try
            {
                List<object> objectsForFolder = new List<object>();

                foreach (object obj in listBoxIptFeatures.Items)
                {
                    FeatureListItem item = obj as FeatureListItem;

                    if (item != null && item.Feature != null)
                    {
                        objectsForFolder.Add(item.Feature);
                    }
                }

                CreateBrowserFolderFromObjects(
                    partDoc,
                    objectsForFolder,
                    "Selected_Features",
                    "элементов");
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem creating browser folder from IPT feature list");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void ButtonIptClearFeatureList_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptClearFeatureList_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            DialogResult result = LoggedMessageBox.Show(
                "Очистить только список элементов и удалить группу myFeatureGroup?",
                "Clear IPT feature group",
                MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question);

            if (result != DialogResult.OK)
            {
                return;
            }

            try
            {
                int removedFeatureCount = ClearGroupFromPartDocument(partDoc, "myFeatureGroup", "FeatureGroup1", "Group1");
                listBoxIptFeatures.Items.Clear();
                UpdateIptFeatureListCaption();
                LoggedMessageBox.Show("Список элементов очищен. Удалено из группы элементов: " + removedFeatureCount.ToString());
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem clearing IPT feature list");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void ButtonIptRemoveSelectedFeature_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptRemoveSelectedFeature_Click"))
            {
            RemoveSelectedIptFeaturesFromListAndGroup();
        
            }}

        private void listBoxIptFeatures_KeyDown(object sender, KeyEventArgs e)
        {
            using (AppLogger.Scope("listBoxIptFeatures_KeyDown"))
            {
            if (e.KeyCode == Keys.Delete)
            {
                RemoveSelectedIptFeaturesFromListAndGroup();
                e.Handled = true;
            }
        
            }}

        private void ButtonIptRemoveSelected_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptRemoveSelected_Click"))
            {
            RemoveSelectedIptBodiesFromListAndGroup();
        
            }}

        private void listBoxIptBodies_KeyDown(object sender, KeyEventArgs e)
        {
            using (AppLogger.Scope("listBoxIptBodies_KeyDown"))
            {
            if (e.KeyCode == Keys.Delete)
            {
                RemoveSelectedIptBodiesFromListAndGroup();
                e.Handled = true;
            }
        
            }}

        private void RemoveSelectedIptBodiesFromListAndGroup()
        {
            using (AppLogger.Scope("RemoveSelectedIptBodiesFromListAndGroup"))
            {
            if (listBoxIptBodies.SelectedItems.Count == 0)
            {
                LoggedMessageBox.Show("Выберите одну или несколько строк списка для удаления.");
                return;
            }

            List<BodyListItem> selectedItems = new List<BodyListItem>();

            foreach (object obj in listBoxIptBodies.SelectedItems)
            {
                BodyListItem item = obj as BodyListItem;

                if (item != null)
                {
                    selectedItems.Add(item);
                }
            }

            int removedCount = 0;

            foreach (BodyListItem item in selectedItems)
            {
                if (RemoveBodyFromGroup(item.Body))
                {
                    removedCount++;
                }

                listBoxIptBodies.Items.Remove(item);
            }

            UpdateIptGroupListCaption();
            LoggedMessageBox.Show("Удалено из списка и группы: " + removedCount.ToString());
        
            }}

        private void RefreshIptFeatureList(PartDocument partDoc)
        {
            using (AppLogger.Scope("RefreshIptFeatureList"))
            {
            if (partDoc == null || this.IsDisposed)
            {
                return;
            }

            if (this.InvokeRequired)
            {
                RunOnUiThread(delegate { RefreshIptFeatureList(partDoc); });
                return;
            }

            bool beginUpdateStarted = false;

            try
            {
                listBoxIptFeatures.BeginUpdate();
                beginUpdateStarted = true;
                listBoxIptFeatures.Items.Clear();

                AttributeManager attbMan = partDoc.AttributeManager;
                ObjectCollection objsCol = attbMan.FindObjects(
                    "myFeatureGroup",
                    "FeatureGroup1",
                    "Group1");

                HashSet<IntPtr> featureKeys = new HashSet<IntPtr>();
                int index = 1;

                foreach (object obj in objsCol)
                {
                    if (obj == null)
                    {
                        continue;
                    }

                    IntPtr key = GetComIdentityKey(obj);

                    if (key != IntPtr.Zero && featureKeys.Contains(key))
                    {
                        continue;
                    }

                    if (key != IntPtr.Zero)
                    {
                        featureKeys.Add(key);
                    }

                    listBoxIptFeatures.Items.Add(new FeatureListItem(obj, GetFeatureDisplayName(obj, index), key));
                    index++;
                }
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem refreshing IPT feature list");
                LoggedMessageBox.Show(ex.ToString());
            }
            finally
            {
                if (beginUpdateStarted)
                {
                    listBoxIptFeatures.EndUpdate();
                }

                UpdateIptFeatureListCaption();
            }
        
            }}

        private void UpdateIptFeatureListCaption()
        {
            using (AppLogger.Scope("UpdateIptFeatureListCaption"))
            {
            if (this.IsDisposed)
            {
                return;
            }

            if (this.InvokeRequired)
            {
                RunOnUiThread(UpdateIptFeatureListCaption);
                return;
            }

            labelIptFeatureList.Text = "Features / элементы, связанные с телами: " + listBoxIptFeatures.Items.Count.ToString();
        
            }}

        private static int AddFeaturesForBodyToGroup(SurfaceBody body)
        {
            using (AppLogger.Scope("AddFeaturesForBodyToGroup"))
            {
            if (body == null)
            {
                return 0;
            }

            List<object> features = GetFeaturesForBody(body);
            int added = 0;

            foreach (object feature in features)
            {
                if (AddFeatureToGroup(feature))
                {
                    added++;
                }
            }

            return added;
        
            }}

        private static List<object> GetFeaturesForBody(SurfaceBody body)
        {
            using (AppLogger.Scope("GetFeaturesForBody"))
            {
            List<object> result = new List<object>();
            HashSet<IntPtr> featureKeys = new HashSet<IntPtr>();

            Action<object> addFeature = delegate (object feature)
            {
                if (feature == null)
                {
                    return;
                }

                IntPtr key = GetComIdentityKey(feature);

                if (key != IntPtr.Zero && featureKeys.Contains(key))
                {
                    return;
                }

                if (key != IntPtr.Zero)
                {
                    featureKeys.Add(key);
                }

                result.Add(feature);
            };

            // Best case: some Inventor objects expose the feature that created the whole body.
            try
            {
                dynamic dynBody = body;
                addFeature(dynBody.CreatedByFeature);
            }
            catch
            {
            }

            // Reliable fallback: scan faces of the body and collect the features that created those faces.
            // This is done only for the grouped bodies, not for every face in the whole document.
            try
            {
                foreach (Face face in body.Faces)
                {
                    try
                    {
                        dynamic dynFace = face;
                        addFeature(dynFace.CreatedByFeature);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }

            return result;
        
            }}

        private static bool AddFeatureToGroup(object feature)
        {
            using (AppLogger.Scope("AddFeatureToGroup"))
            {
            AttributeSets attbSets = GetAttributeSetsFromInventorObject(feature);

            if (attbSets == null)
            {
                return false;
            }

            if (AttributeSetNameIsUsed(attbSets, "myFeatureGroup"))
            {
                return false;
            }

            AttributeSet attbSet = attbSets.Add("myFeatureGroup");

            Inventor.Attribute attb = attbSet.Add(
                "FeatureGroup1",
                ValueTypeEnum.kStringType,
                "Group1");

            return true;
        
            }}

        private static bool RemoveFeatureFromGroup(object feature)
        {
            using (AppLogger.Scope("RemoveFeatureFromGroup"))
            {
            return RemoveAttributeGroupFromInventorObject(feature, "myFeatureGroup");
        
            }}

        private void RemoveSelectedIptFeaturesFromListAndGroup()
        {
            using (AppLogger.Scope("RemoveSelectedIptFeaturesFromListAndGroup"))
            {
            if (listBoxIptFeatures.SelectedItems.Count == 0)
            {
                LoggedMessageBox.Show("Выберите одну или несколько строк списка элементов для удаления.");
                return;
            }

            List<FeatureListItem> selectedItems = new List<FeatureListItem>();

            foreach (object obj in listBoxIptFeatures.SelectedItems)
            {
                FeatureListItem item = obj as FeatureListItem;

                if (item != null)
                {
                    selectedItems.Add(item);
                }
            }

            int removedCount = 0;

            foreach (FeatureListItem item in selectedItems)
            {
                if (RemoveFeatureFromGroup(item.Feature))
                {
                    removedCount++;
                }

                listBoxIptFeatures.Items.Remove(item);
            }

            UpdateIptFeatureListCaption();
            LoggedMessageBox.Show("Удалено из списка элементов и группы: " + removedCount.ToString());
        
            }}

        private static string GetFeatureDisplayName(object feature, int index)
        {
            using (AppLogger.Scope("GetFeatureDisplayName"))
            {
            string name = null;
            string typeText = null;
            string suppressedText = string.Empty;

            try
            {
                dynamic dynFeature = feature;
                name = dynFeature.Name as string;
            }
            catch
            {
            }

            if (string.IsNullOrWhiteSpace(name))
            {
                name = "PartFeature";
            }

            try
            {
                dynamic dynFeature = feature;
                typeText = Convert.ToString(dynFeature.Type);
            }
            catch
            {
            }

            try
            {
                dynamic dynFeature = feature;
                bool suppressed = Convert.ToBoolean(dynFeature.Suppressed);
                suppressedText = suppressed ? " [suppressed]" : string.Empty;
            }
            catch
            {
            }

            if (!string.IsNullOrWhiteSpace(typeText))
            {
                return index.ToString("000") + " - " + name + " [" + typeText + "]" + suppressedText;
            }

            return index.ToString("000") + " - " + name + suppressedText;
        
            }}

        private static AttributeSets GetAttributeSetsFromInventorObject(object inventorObject)
        {
            using (AppLogger.Scope("GetAttributeSetsFromInventorObject"))
            {
            if (inventorObject == null)
            {
                return null;
            }

            try
            {
                dynamic dynObj = inventorObject;
                return (AttributeSets)dynObj.AttributeSets;
            }
            catch
            {
                return null;
            }
        
            }}

        private static bool RemoveAttributeGroupFromInventorObject(object inventorObject, string setName)
        {
            using (AppLogger.Scope("RemoveAttributeGroupFromInventorObject"))
            {
            if (inventorObject == null)
            {
                return false;
            }

            AttributeSets attbSets = GetAttributeSetsFromInventorObject(inventorObject);

            if (attbSets == null || !AttributeSetNameIsUsed(attbSets, setName))
            {
                return false;
            }

            try
            {
                dynamic sets = attbSets;
                AttributeSet attbSet = sets.Item(setName);
                attbSet.Delete();
                return true;
            }
            catch
            {
                try
                {
                    dynamic sets = attbSets;
                    AttributeSet attbSet = sets[setName];
                    attbSet.Delete();
                    return true;
                }
                catch
                {
                    return false;
                }
            }
        
            }}

        private static int ClearGroupFromPartDocument(PartDocument partDoc, string setName, string attributeName, string attributeValue)
        {
            using (AppLogger.Scope("ClearGroupFromPartDocument"))
            {
            AttributeManager attbMan = partDoc.AttributeManager;
            ObjectCollection objsCol = attbMan.FindObjects(setName, attributeName, attributeValue);

            List<object> objectsToRemove = new List<object>();

            foreach (object obj in objsCol)
            {
                if (obj != null)
                {
                    objectsToRemove.Add(obj);
                }
            }

            int removedCount = 0;

            foreach (object obj in objectsToRemove)
            {
                if (RemoveAttributeGroupFromInventorObject(obj, setName))
                {
                    removedCount++;
                }
            }

            return removedCount;
        
            }}

        private void CreateBrowserFolderFromObjects(PartDocument partDoc, List<object> nativeObjects, string folderPrefix, string itemKindText)
        {
            using (AppLogger.Scope("CreateBrowserFolderFromObjects"))
            {
            if (nativeObjects == null || nativeObjects.Count == 0)
            {
                LoggedMessageBox.Show("Нет объектов для создания папки.");
                return;
            }

            BrowserPane modelPane = GetModelBrowserPane(partDoc);

            if (modelPane == null)
            {
                LoggedMessageBox.Show(
                    "Не удалось получить Model BrowserPane текущей детали.\r\n\r\n" +
                    "Я попробовал имена Model/Модель, ActivePane и перебор всех BrowserPanes.\r\n\r\n" +
                    "Список BrowserPanes, который вернул Inventor:\r\n" +
                    GetBrowserPaneDebugList(partDoc));
                return;
            }

            ObjectCollection browserNodes = _invApp.TransientObjects.CreateObjectCollection();
            HashSet<IntPtr> addedNodeKeys = new HashSet<IntPtr>();
            int missedCount = 0;

            foreach (object nativeObject in nativeObjects)
            {
                BrowserNode node;

                if (!TryGetBrowserNodeFromObject(modelPane, nativeObject, out node))
                {
                    missedCount++;
                    continue;
                }

                IntPtr nodeKey = GetComIdentityKey(node);

                if (nodeKey != IntPtr.Zero && addedNodeKeys.Contains(nodeKey))
                {
                    continue;
                }

                if (nodeKey != IntPtr.Zero)
                {
                    addedNodeKeys.Add(nodeKey);
                }

                browserNodes.Add(node);
            }

            if (browserNodes.Count == 0)
            {
                LoggedMessageBox.Show(
                    "Не удалось получить BrowserNode ни для одного объекта.\r\n\r\n" +
                    "Для некоторых версий Inventor API папки в .ipt могут работать ограниченно. " +
                    "Попробуйте кнопку папки для элементов/features, если папка для тел не создаётся.");
                return;
            }

            string folderName = folderPrefix + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            BrowserFolder folder = null;

            try
            {
                folder = modelPane.AddBrowserFolder(folderName, browserNodes);
            }
            catch
            {
                try
                {
                    // Fallback for Interop versions where AddBrowserFolder is easier through late binding.
                    dynamic dynPane = modelPane;
                    folder = (BrowserFolder)dynPane.AddBrowserFolder(folderName, browserNodes);
                }
                catch (Exception ex)
                {
                    LoggedMessageBox.Show(
                        "Inventor не смог создать Browser Folder.\r\n\r\n" +
                        "Возможно, эта версия Inventor ограничивает папки в .ipt для выбранного типа объектов.\r\n" +
                        "Попробуйте создать папку по списку элементов/features.\r\n\r\n" +
                        ex.ToString());
                    return;
                }
            }

            try
            {
                dynamic dynPaneUpdate = modelPane;
                dynPaneUpdate.Update();
            }
            catch
            {
            }

            LoggedMessageBox.Show(
                "Папка создана в дереве Inventor.\r\n\r\n" +
                "Имя папки: " + folderName + "\r\n" +
                "Добавлено BrowserNode: " + browserNodes.Count.ToString() + "\r\n" +
                "Не удалось найти узел для объектов: " + missedCount.ToString() + "\r\n" +
                "Тип списка: " + itemKindText);

            RefreshIptBrowserTree(partDoc);
        
            }}

        // ============================================================
        // .ipt browser tree area
        // Shows the Inventor model browser tree as an editable table.
        // Name can be pushed back to Inventor. X/Y/Z are RangeBox center
        // coordinates in the current document length units. For SurfaceBody
        // rows, editing X/Y/Z creates a MoveFeature using AddFreeDrag.
        // ============================================================
        private const int BrowserGridColDepth = 0;
        private const int BrowserGridColType = 1;
        private const int BrowserGridColName = 2;
        private const int BrowserGridColX = 3;
        private const int BrowserGridColY = 4;
        private const int BrowserGridColZ = 5;

        private void ButtonIptRefreshBrowserTree_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptRefreshBrowserTree_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            RefreshIptBrowserTree(partDoc);
        
            }}

        private void ButtonIptCopyBrowserTree_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptCopyBrowserTree_Click"))
            {
            if (dataGridViewIptBrowserTree.Rows.Count == 0)
            {
                LoggedMessageBox.Show("Дерево пустое. Сначала нажмите Refresh browser tree.");
                return;
            }

            string text = GetBrowserTreeGridText();

            if (string.IsNullOrWhiteSpace(text))
            {
                LoggedMessageBox.Show("Не удалось получить текст дерева.");
                return;
            }

            Clipboard.SetText(text);
            LoggedMessageBox.Show("Дерево с координатами скопировано в буфер обмена.");
        
            }}

        private void ButtonIptSaveBrowserTree_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptSaveBrowserTree_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            try
            {
                BrowserTreeExport export = BuildBrowserTreeExport(partDoc);

                if (export == null || export.Root == null)
                {
                    LoggedMessageBox.Show("Не удалось построить дерево браузера Inventor.");
                    return;
                }

                string defaultFileName = "inventor_ipt_tree.json";
                string initialDirectory = System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory);

                try
                {
                    if (!string.IsNullOrWhiteSpace(partDoc.FullFileName))
                    {
                        initialDirectory = System.IO.Path.GetDirectoryName(partDoc.FullFileName);
                        defaultFileName = System.IO.Path.GetFileNameWithoutExtension(partDoc.FullFileName) + ".tree.json";
                    }
                }
                catch
                {
                }

                using (SaveFileDialog dialog = new SaveFileDialog())
                {
                    dialog.Title = "Save IPT browser tree JSON";
                    dialog.Filter = "JSON tree file (*.json)|*.json|Text tree file (*.txt)|*.txt|All files (*.*)|*.*";
                    dialog.FileName = defaultFileName;
                    dialog.InitialDirectory = initialDirectory;
                    dialog.OverwritePrompt = true;

                    if (dialog.ShowDialog(this) != DialogResult.OK)
                    {
                        return;
                    }

                    string extension = System.IO.Path.GetExtension(dialog.FileName).ToLowerInvariant();

                    if (extension == ".txt")
                    {
                        System.IO.File.WriteAllText(dialog.FileName, BuildPlainTextTree(export), Encoding.UTF8);
                    }
                    else
                    {
                        System.IO.File.WriteAllText(dialog.FileName, BuildJsonTree(export), Encoding.UTF8);
                    }

                    LoggedMessageBox.Show(
                        "Дерево сохранено с координатами X/Y/Z.\r\n\r\n" +
                        "Теперь можно передавать два файла:\r\n" +
                        "1) исходный .ipt\r\n" +
                        "2) файл дерева: " + System.IO.Path.GetFileName(dialog.FileName));
                }
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem saving IPT browser tree");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void ButtonIptApplyBrowserTreeEdits_Click(object sender, EventArgs e)
        {
            using (AppLogger.Scope("ButtonIptApplyBrowserTreeEdits_Click"))
            {
            if (!TryGetActivePartDocument(out PartDocument partDoc))
            {
                return;
            }

            if (dataGridViewIptBrowserTree.Rows.Count == 0)
            {
                LoggedMessageBox.Show("Таблица дерева пустая. Сначала нажмите Refresh browser tree.");
                return;
            }

            DialogResult answer = LoggedMessageBox.Show(
                "Передать изменения имени и координат X/Y/Z обратно в Inventor?\r\n\r\n" +
                "Важно: изменение координат для тел создаёт MoveFeature в истории детали.",
                "Apply edited tree to Inventor",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (answer != DialogResult.Yes)
            {
                return;
            }

            int renamedCount = 0;
            int movedCount = 0;
            int failedCount = 0;

            try
            {
                dataGridViewIptBrowserTree.EndEdit();

                foreach (DataGridViewRow row in dataGridViewIptBrowserTree.Rows)
                {
                    BrowserTreeGridItem item = row.Tag as BrowserTreeGridItem;

                    if (item == null)
                    {
                        continue;
                    }

                    string newName = Convert.ToString(row.Cells[BrowserGridColName].Value);
                    newName = newName == null ? string.Empty : newName.Trim();

                    if (!string.IsNullOrWhiteSpace(newName) && newName != item.OriginalName)
                    {
                        if (TrySetInventorObjectName(item.NativeObject, item.Node, newName))
                        {
                            renamedCount++;
                            item.OriginalName = newName;
                        }
                        else
                        {
                            failedCount++;
                        }
                    }

                    if (item.CanMove && item.NativeObject is SurfaceBody)
                    {
                        double targetX;
                        double targetY;
                        double targetZ;

                        if (!TryParseGridDouble(row.Cells[BrowserGridColX].Value, out targetX) ||
                            !TryParseGridDouble(row.Cells[BrowserGridColY].Value, out targetY) ||
                            !TryParseGridDouble(row.Cells[BrowserGridColZ].Value, out targetZ))
                        {
                            continue;
                        }

                        double currentX;
                        double currentY;
                        double currentZ;

                        if (!TryGetObjectCenterInDocumentUnits(partDoc, item.NativeObject, out currentX, out currentY, out currentZ))
                        {
                            continue;
                        }

                        double dxDoc = targetX - currentX;
                        double dyDoc = targetY - currentY;
                        double dzDoc = targetZ - currentZ;

                        if (Math.Abs(dxDoc) < 0.000001 && Math.Abs(dyDoc) < 0.000001 && Math.Abs(dzDoc) < 0.000001)
                        {
                            continue;
                        }

                        double dxDb = ConvertDocumentLengthToDatabaseUnits(partDoc, dxDoc);
                        double dyDb = ConvertDocumentLengthToDatabaseUnits(partDoc, dyDoc);
                        double dzDb = ConvertDocumentLengthToDatabaseUnits(partDoc, dzDoc);

                        if (MoveSurfaceBodyByDatabaseVector(partDoc, (SurfaceBody)item.NativeObject, dxDb, dyDb, dzDb))
                        {
                            movedCount++;
                        }
                        else
                        {
                            failedCount++;
                        }
                    }
                }

                try
                {
                    partDoc.Update();
                }
                catch
                {
                }

                RefreshIptGroupList(partDoc);
                RefreshIptFeatureList(partDoc);
                RefreshIptBrowserTree(partDoc);

                LoggedMessageBox.Show(
                    "Изменения переданы в Inventor.\r\n\r\n" +
                    "Переименовано: " + renamedCount.ToString() + "\r\n" +
                    "Перемещено тел: " + movedCount.ToString() + "\r\n" +
                    "Ошибок/пропусков: " + failedCount.ToString());
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem applying edited tree to Inventor");
                LoggedMessageBox.Show(ex.ToString());
            }
        
            }}

        private void RefreshIptBrowserTree(PartDocument partDoc)
        {
            using (AppLogger.Scope("RefreshIptBrowserTree"))
            {
            if (partDoc == null || this.IsDisposed)
            {
                return;
            }

            if (this.InvokeRequired)
            {
                RunOnUiThread(delegate { RefreshIptBrowserTree(partDoc); });
                return;
            }

            try
            {
                List<BrowserTreeGridItem> items = BuildBrowserTreeGridItems(partDoc, 5000);

                dataGridViewIptBrowserTree.SuspendLayout();
                dataGridViewIptBrowserTree.Rows.Clear();

                foreach (BrowserTreeGridItem item in items)
                {
                    int rowIndex = dataGridViewIptBrowserTree.Rows.Add(
                        item.Depth.ToString(CultureInfo.InvariantCulture),
                        item.ObjectKind,
                        item.Name,
                        item.HasCenter ? FormatGridDouble(item.X) : string.Empty,
                        item.HasCenter ? FormatGridDouble(item.Y) : string.Empty,
                        item.HasCenter ? FormatGridDouble(item.Z) : string.Empty);

                    DataGridViewRow row = dataGridViewIptBrowserTree.Rows[rowIndex];
                    row.Tag = item;

                    if (!item.CanRename)
                    {
                        row.Cells[BrowserGridColName].ReadOnly = true;
                        row.Cells[BrowserGridColName].Style.BackColor = System.Drawing.Color.Gainsboro;
                    }

                    if (!item.CanMove)
                    {
                        row.Cells[BrowserGridColX].ReadOnly = true;
                        row.Cells[BrowserGridColY].ReadOnly = true;
                        row.Cells[BrowserGridColZ].ReadOnly = true;
                        row.Cells[BrowserGridColX].Style.BackColor = System.Drawing.Color.Gainsboro;
                        row.Cells[BrowserGridColY].Style.BackColor = System.Drawing.Color.Gainsboro;
                        row.Cells[BrowserGridColZ].Style.BackColor = System.Drawing.Color.Gainsboro;
                    }
                }
            }
            catch (Exception ex)
            {
                LoggedMessageBox.Show("Problem refreshing IPT browser tree table");
                LoggedMessageBox.Show(ex.ToString());
            }
            finally
            {
                dataGridViewIptBrowserTree.ResumeLayout();
                UpdateIptBrowserTreeCaption();
            }
        
            }}

        private void UpdateIptBrowserTreeCaption()
        {
            using (AppLogger.Scope("UpdateIptBrowserTreeCaption"))
            {
            if (this.IsDisposed)
            {
                return;
            }

            if (this.InvokeRequired)
            {
                RunOnUiThread(UpdateIptBrowserTreeCaption);
                return;
            }

            labelIptBrowserTree.Text = "Browser tree / дерево браузера Inventor: " + dataGridViewIptBrowserTree.Rows.Count.ToString() +
                "   | редактируемые колонки: Name, X, Y, Z";
        
            }}

        private List<BrowserTreeGridItem> BuildBrowserTreeGridItems(PartDocument partDoc, int maxCount)
        {
            using (AppLogger.Scope("BuildBrowserTreeGridItems"))
            {
            List<BrowserTreeGridItem> items = new List<BrowserTreeGridItem>();
            BrowserPane modelPane = GetModelBrowserPane(partDoc);

            if (modelPane == null)
            {
                LoggedMessageBox.Show(
                    "Не удалось получить Model BrowserPane текущей детали.\r\n\r\n" +
                    "Список BrowserPanes, который вернул Inventor:\r\n" +
                    GetBrowserPaneDebugList(partDoc));
                return items;
            }

            AppendBrowserTreeGridItems(partDoc, modelPane.TopNode, 0, items, new NodeCounter(maxCount));
            return items;
        
            }}

        private void AppendBrowserTreeGridItems(PartDocument partDoc, BrowserNode browserNode, int depth, List<BrowserTreeGridItem> items, NodeCounter counter)
        {
            using (AppLogger.Scope("AppendBrowserTreeGridItems"))
            {
            if (browserNode == null || counter.Count >= counter.MaxCount)
            {
                return;
            }

            counter.Count++;

            object nativeObject = TryGetNativeObjectFromBrowserNode(browserNode);
            string name = GetBrowserNodeDisplayName(browserNode);
            string kind = SafeGetNativeObjectKind(nativeObject, browserNode);

            double x;
            double y;
            double z;
            bool hasCenter = TryGetObjectCenterInDocumentUnits(partDoc, nativeObject, out x, out y, out z);

            BrowserTreeGridItem item = new BrowserTreeGridItem();
            item.Node = browserNode;
            item.NativeObject = nativeObject;
            item.Depth = depth;
            item.Name = name;
            item.OriginalName = name;
            item.ObjectKind = kind;
            item.HasCenter = hasCenter;
            item.X = x;
            item.Y = y;
            item.Z = z;
            item.CanMove = nativeObject is SurfaceBody;
            item.CanRename = nativeObject != null || browserNode != null;
            items.Add(item);

            if (depth > 25 || counter.Count >= counter.MaxCount)
            {
                return;
            }

            try
            {
                dynamic dynNode = browserNode;
                dynamic children = dynNode.BrowserNodes;
                int childCount = (int)children.Count;

                for (int i = 1; i <= childCount; i++)
                {
                    BrowserNode child = null;

                    try
                    {
                        child = (BrowserNode)children.Item(i);
                    }
                    catch
                    {
                        try
                        {
                            child = (BrowserNode)children[i];
                        }
                        catch
                        {
                            child = null;
                        }
                    }

                    if (child != null)
                    {
                        AppendBrowserTreeGridItems(partDoc, child, depth + 1, items, counter);
                    }

                    if (counter.Count >= counter.MaxCount)
                    {
                        break;
                    }
                }
            }
            catch
            {
            }
        
            }}

        private BrowserTreeExport BuildBrowserTreeExport(PartDocument partDoc)
        {
            using (AppLogger.Scope("BuildBrowserTreeExport"))
            {
            BrowserPane modelPane = GetModelBrowserPane(partDoc);

            if (modelPane == null)
            {
                LoggedMessageBox.Show(
                    "Не удалось получить Model BrowserPane текущей детали.\r\n\r\n" +
                    "Список BrowserPanes, который вернул Inventor:\r\n" +
                    GetBrowserPaneDebugList(partDoc));
                return null;
            }

            BrowserTreeExport export = new BrowserTreeExport();
            export.Format = "InventorIptBrowserTree";
            export.Version = "0.4.0";
            export.ExportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            export.DocumentFullFileName = SafeGetPartFullFileName(partDoc);
            export.DocumentDisplayName = SafeGetPartDisplayName(partDoc);
            export.BrowserPaneName = SafeGetBrowserPaneName(modelPane);
            export.LengthUnits = SafeGetPartLengthUnits(partDoc);
            export.Root = BuildBrowserTreeNode(partDoc, modelPane.TopNode, 0, new NodeCounter(5000));
            return export;
        
            }}

        private static BrowserTreeNode BuildBrowserTreeNode(PartDocument partDoc, BrowserNode browserNode, int depth, NodeCounter counter)
        {
            using (AppLogger.Scope("BuildBrowserTreeNode"))
            {
            BrowserTreeNode result = new BrowserTreeNode();

            if (browserNode == null)
            {
                result.Name = "<null BrowserNode>";
                return result;
            }

            counter.Count++;
            result.Name = GetBrowserNodeDisplayName(browserNode);
            result.ObjectKind = SafeGetNativeObjectKind(TryGetNativeObjectFromBrowserNode(browserNode), browserNode);

            object nativeObject = TryGetNativeObjectFromBrowserNode(browserNode);
            double x;
            double y;
            double z;
            result.HasCenter = TryGetObjectCenterInDocumentUnits(partDoc, nativeObject, out x, out y, out z);
            result.X = x;
            result.Y = y;
            result.Z = z;

            if (depth > 25 || counter.Count >= counter.MaxCount)
            {
                return result;
            }

            try
            {
                dynamic dynNode = browserNode;
                dynamic children = dynNode.BrowserNodes;
                int childCount = (int)children.Count;

                for (int i = 1; i <= childCount; i++)
                {
                    if (counter.Count >= counter.MaxCount)
                    {
                        BrowserTreeNode truncated = new BrowserTreeNode();
                        truncated.Name = "<tree truncated: node limit reached>";
                        result.Children.Add(truncated);
                        break;
                    }

                    BrowserNode child = null;

                    try
                    {
                        child = (BrowserNode)children.Item(i);
                    }
                    catch
                    {
                        try
                        {
                            child = (BrowserNode)children[i];
                        }
                        catch
                        {
                            child = null;
                        }
                    }

                    if (child != null)
                    {
                        result.Children.Add(BuildBrowserTreeNode(partDoc, child, depth + 1, counter));
                    }
                }
            }
            catch
            {
            }

            return result;
        
            }}

        private static string GetBrowserNodeDisplayName(BrowserNode node)
        {
            using (AppLogger.Scope("GetBrowserNodeDisplayName"))
            {
            if (node == null)
            {
                return "<null>";
            }

            string text = null;

            try
            {
                dynamic dynNode = node;
                dynamic definition = dynNode.BrowserNodeDefinition;
                text = Convert.ToString(definition.Label);
            }
            catch
            {
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    dynamic dynNode = node;
                    dynamic definition = dynNode.BrowserNodeDefinition;
                    text = Convert.ToString(definition.DisplayName);
                }
                catch
                {
                }
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    dynamic dynNode = node;
                    text = Convert.ToString(dynNode.FullPath);
                }
                catch
                {
                }
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    dynamic dynNode = node;
                    text = Convert.ToString(dynNode.Name);
                }
                catch
                {
                }
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    object nativeObject = TryGetNativeObjectFromBrowserNode(node);
                    dynamic nativeDyn = nativeObject;
                    text = Convert.ToString(nativeDyn.Name);
                }
                catch
                {
                }
            }

            if (string.IsNullOrWhiteSpace(text))
            {
                text = "<BrowserNode>";
            }

            return text;
        
            }}

        private string GetBrowserTreeGridText()
        {
            using (AppLogger.Scope("GetBrowserTreeGridText"))
            {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Level\tType\tName\tX\tY\tZ");

            foreach (DataGridViewRow row in dataGridViewIptBrowserTree.Rows)
            {
                sb.Append(Convert.ToString(row.Cells[BrowserGridColDepth].Value));
                sb.Append('\t');
                sb.Append(Convert.ToString(row.Cells[BrowserGridColType].Value));
                sb.Append('\t');
                sb.Append(Convert.ToString(row.Cells[BrowserGridColName].Value));
                sb.Append('\t');
                sb.Append(Convert.ToString(row.Cells[BrowserGridColX].Value));
                sb.Append('\t');
                sb.Append(Convert.ToString(row.Cells[BrowserGridColY].Value));
                sb.Append('\t');
                sb.AppendLine(Convert.ToString(row.Cells[BrowserGridColZ].Value));
            }

            return sb.ToString();
        
            }}

        private static string BuildPlainTextTree(BrowserTreeExport export)
        {
            using (AppLogger.Scope("BuildPlainTextTree"))
            {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Inventor IPT Browser Tree");
            sb.AppendLine("Version: " + export.Version);
            sb.AppendLine("ExportedAt: " + export.ExportedAt);
            sb.AppendLine("Document: " + export.DocumentFullFileName);
            sb.AppendLine("BrowserPane: " + export.BrowserPaneName);
            sb.AppendLine("LengthUnits: " + export.LengthUnits);
            sb.AppendLine();
            AppendBrowserTreeNodeText(sb, export.Root, 0);
            return sb.ToString();
        
            }}

        private static void AppendBrowserTreeNodeText(StringBuilder sb, BrowserTreeNode node, int depth)
        {
            using (AppLogger.Scope("AppendBrowserTreeNodeText"))
            {
            if (node == null)
            {
                return;
            }

            sb.Append(new string(' ', depth * 2));
            sb.Append(node.Name);
            sb.Append(" [");
            sb.Append(node.ObjectKind);
            sb.Append(']');

            if (node.HasCenter)
            {
                sb.Append("  XYZ=(");
                sb.Append(FormatGridDouble(node.X));
                sb.Append(", ");
                sb.Append(FormatGridDouble(node.Y));
                sb.Append(", ");
                sb.Append(FormatGridDouble(node.Z));
                sb.Append(')');
            }

            sb.AppendLine();

            foreach (BrowserTreeNode child in node.Children)
            {
                AppendBrowserTreeNodeText(sb, child, depth + 1);
            }
        
            }}

        private static string BuildJsonTree(BrowserTreeExport export)
        {
            using (AppLogger.Scope("BuildJsonTree"))
            {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("{");
            AppendJsonProperty(sb, 1, "format", export.Format, true);
            AppendJsonProperty(sb, 1, "version", export.Version, true);
            AppendJsonProperty(sb, 1, "exportedAt", export.ExportedAt, true);
            AppendJsonProperty(sb, 1, "documentDisplayName", export.DocumentDisplayName, true);
            AppendJsonProperty(sb, 1, "documentFullFileName", export.DocumentFullFileName, true);
            AppendJsonProperty(sb, 1, "browserPaneName", export.BrowserPaneName, true);
            AppendJsonProperty(sb, 1, "lengthUnits", export.LengthUnits, true);
            sb.AppendLine("  \"tree\":");
            AppendJsonBrowserTreeNode(sb, export.Root, 1);
            sb.AppendLine();
            sb.AppendLine("}");
            return sb.ToString();
        
            }}

        private static void AppendJsonProperty(StringBuilder sb, int indent, string name, string value, bool comma)
        {
            using (AppLogger.Scope("AppendJsonProperty"))
            {
            sb.Append(new string(' ', indent * 2));
            sb.Append('"');
            sb.Append(JsonEscape(name));
            sb.Append("\": ");
            sb.Append('"');
            sb.Append(JsonEscape(value));
            sb.Append('"');

            if (comma)
            {
                sb.Append(',');
            }

            sb.AppendLine();
        
            }}

        private static void AppendJsonNumberOrNullProperty(StringBuilder sb, int indent, string name, bool hasValue, double value, bool comma)
        {
            using (AppLogger.Scope("AppendJsonNumberOrNullProperty"))
            {
            sb.Append(new string(' ', indent * 2));
            sb.Append('"');
            sb.Append(JsonEscape(name));
            sb.Append("\": ");

            if (hasValue)
            {
                sb.Append(value.ToString("0.######", CultureInfo.InvariantCulture));
            }
            else
            {
                sb.Append("null");
            }

            if (comma)
            {
                sb.Append(',');
            }

            sb.AppendLine();
        
            }}

        private static void AppendJsonBoolProperty(StringBuilder sb, int indent, string name, bool value, bool comma)
        {
            using (AppLogger.Scope("AppendJsonBoolProperty"))
            {
            sb.Append(new string(' ', indent * 2));
            sb.Append('"');
            sb.Append(JsonEscape(name));
            sb.Append("\": ");
            sb.Append(value ? "true" : "false");

            if (comma)
            {
                sb.Append(',');
            }

            sb.AppendLine();
        
            }}

        private static void AppendJsonBrowserTreeNode(StringBuilder sb, BrowserTreeNode node, int indent)
        {
            using (AppLogger.Scope("AppendJsonBrowserTreeNode"))
            {
            if (node == null)
            {
                sb.Append("null");
                return;
            }

            sb.Append(new string(' ', indent * 2));
            sb.AppendLine("{");
            AppendJsonProperty(sb, indent + 1, "name", node.Name, true);
            AppendJsonProperty(sb, indent + 1, "type", node.ObjectKind, true);
            AppendJsonBoolProperty(sb, indent + 1, "hasCenter", node.HasCenter, true);
            AppendJsonNumberOrNullProperty(sb, indent + 1, "x", node.HasCenter, node.X, true);
            AppendJsonNumberOrNullProperty(sb, indent + 1, "y", node.HasCenter, node.Y, true);
            AppendJsonNumberOrNullProperty(sb, indent + 1, "z", node.HasCenter, node.Z, true);
            sb.Append(new string(' ', (indent + 1) * 2));
            sb.AppendLine("\"children\": [");

            for (int i = 0; i < node.Children.Count; i++)
            {
                AppendJsonBrowserTreeNode(sb, node.Children[i], indent + 2);

                if (i < node.Children.Count - 1)
                {
                    sb.Append(',');
                }

                sb.AppendLine();
            }

            sb.Append(new string(' ', (indent + 1) * 2));
            sb.AppendLine("]");
            sb.Append(new string(' ', indent * 2));
            sb.Append('}');
        
            }}

        private static string JsonEscape(string value)
        {
            using (AppLogger.Scope("JsonEscape"))
            {
            if (value == null)
            {
                return string.Empty;
            }

            StringBuilder sb = new StringBuilder();

            foreach (char c in value)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (char.IsControl(c))
                        {
                            sb.Append("\\u");
                            sb.Append(((int)c).ToString("x4"));
                        }
                        else
                        {
                            sb.Append(c);
                        }
                        break;
                }
            }

            return sb.ToString();
        
            }}

        private static string SafeGetPartFullFileName(PartDocument partDoc)
        {
            using (AppLogger.Scope("SafeGetPartFullFileName"))
            {
            try
            {
                return partDoc.FullFileName;
            }
            catch
            {
                return string.Empty;
            }
        
            }}

        private static string SafeGetPartDisplayName(PartDocument partDoc)
        {
            using (AppLogger.Scope("SafeGetPartDisplayName"))
            {
            try
            {
                return partDoc.DisplayName;
            }
            catch
            {
                return string.Empty;
            }
        
            }}

        private static string SafeGetBrowserPaneName(BrowserPane pane)
        {
            using (AppLogger.Scope("SafeGetBrowserPaneName"))
            {
            try
            {
                return pane.Name;
            }
            catch
            {
                return string.Empty;
            }
        
            }}

        private static string SafeGetPartLengthUnits(PartDocument partDoc)
        {
            using (AppLogger.Scope("SafeGetPartLengthUnits"))
            {
            try
            {
                UnitsOfMeasure uom = partDoc.UnitsOfMeasure;
                return Convert.ToString(uom.LengthUnits);
            }
            catch
            {
                return "document units";
            }
        
            }}

        private static object TryGetNativeObjectFromBrowserNode(BrowserNode node)
        {
            using (AppLogger.Scope("TryGetNativeObjectFromBrowserNode"))
            {
            if (node == null)
            {
                return null;
            }

            try
            {
                dynamic dynNode = node;
                object nativeObject = dynNode.NativeObject;

                if (nativeObject != null)
                {
                    return nativeObject;
                }
            }
            catch
            {
            }

            try
            {
                dynamic dynNode = node;
                dynamic definition = dynNode.BrowserNodeDefinition;
                object nativeObject = definition.NativeObject;

                if (nativeObject != null)
                {
                    return nativeObject;
                }
            }
            catch
            {
            }

            return null;
        
            }}

        private static string SafeGetNativeObjectKind(object nativeObject, BrowserNode node)
        {
            using (AppLogger.Scope("SafeGetNativeObjectKind"))
            {
            if (nativeObject == null)
            {
                return "BrowserNode";
            }

            if (nativeObject is SurfaceBody)
            {
                return "SurfaceBody";
            }

            try
            {
                dynamic dynObj = nativeObject;
                string typeText = Convert.ToString(dynObj.Type);

                if (!string.IsNullOrWhiteSpace(typeText))
                {
                    return typeText;
                }
            }
            catch
            {
            }

            try
            {
                return nativeObject.GetType().Name;
            }
            catch
            {
                return "InventorObject";
            }
        
            }}

        private static bool TryGetObjectCenterInDocumentUnits(PartDocument partDoc, object nativeObject, out double x, out double y, out double z)
        {
            using (AppLogger.Scope("TryGetObjectCenterInDocumentUnits"))
            {
            x = 0;
            y = 0;
            z = 0;

            if (partDoc == null || nativeObject == null)
            {
                return false;
            }

            try
            {
                dynamic dynObj = nativeObject;
                Box box = (Box)dynObj.RangeBox;

                if (box == null)
                {
                    return false;
                }

                double centerX = (box.MinPoint.X + box.MaxPoint.X) / 2.0;
                double centerY = (box.MinPoint.Y + box.MaxPoint.Y) / 2.0;
                double centerZ = (box.MinPoint.Z + box.MaxPoint.Z) / 2.0;

                x = ConvertDatabaseLengthToDocumentUnits(partDoc, centerX);
                y = ConvertDatabaseLengthToDocumentUnits(partDoc, centerY);
                z = ConvertDatabaseLengthToDocumentUnits(partDoc, centerZ);
                return true;
            }
            catch
            {
                return false;
            }
        
            }}

        private static double ConvertDatabaseLengthToDocumentUnits(PartDocument partDoc, double databaseValue)
        {
            using (AppLogger.Scope("ConvertDatabaseLengthToDocumentUnits"))
            {
            try
            {
                UnitsOfMeasure uom = partDoc.UnitsOfMeasure;
                return uom.ConvertUnits(databaseValue, UnitsTypeEnum.kDatabaseLengthUnits, uom.LengthUnits);
            }
            catch
            {
                return databaseValue;
            }
        
            }}

        private static double ConvertDocumentLengthToDatabaseUnits(PartDocument partDoc, double documentValue)
        {
            using (AppLogger.Scope("ConvertDocumentLengthToDatabaseUnits"))
            {
            try
            {
                UnitsOfMeasure uom = partDoc.UnitsOfMeasure;
                return uom.ConvertUnits(documentValue, uom.LengthUnits, UnitsTypeEnum.kDatabaseLengthUnits);
            }
            catch
            {
                return documentValue;
            }
        
            }}

        private bool MoveSurfaceBodyByDatabaseVector(PartDocument partDoc, SurfaceBody body, double dx, double dy, double dz)
        {
            using (AppLogger.Scope("MoveSurfaceBodyByDatabaseVector"))
            {
            if (partDoc == null || body == null)
            {
                return false;
            }

            if (Math.Abs(dx) < 0.0000001 && Math.Abs(dy) < 0.0000001 && Math.Abs(dz) < 0.0000001)
            {
                return true;
            }

            try
            {
                ObjectCollection bodies = _invApp.TransientObjects.CreateObjectCollection();
                bodies.Add(body);

                dynamic compDef = partDoc.ComponentDefinition;
                dynamic moveDef = compDef.Features.MoveFeatures.CreateMoveDefinition(bodies);
                moveDef.AddFreeDrag(dx, dy, dz);
                compDef.Features.MoveFeatures.Add(moveDef);
                return true;
            }
            catch
            {
                return false;
            }
        
            }}

        private static bool TrySetInventorObjectName(object nativeObject, BrowserNode node, string newName)
        {
            using (AppLogger.Scope("TrySetInventorObjectName"))
            {
            if (string.IsNullOrWhiteSpace(newName))
            {
                return false;
            }

            if (nativeObject != null)
            {
                try
                {
                    dynamic dynObj = nativeObject;
                    dynObj.Name = newName;
                    return true;
                }
                catch
                {
                }
            }

            if (node != null)
            {
                try
                {
                    dynamic dynNode = node;
                    dynamic definition = dynNode.BrowserNodeDefinition;
                    definition.Label = newName;
                    return true;
                }
                catch
                {
                }

                try
                {
                    dynamic dynNode = node;
                    dynNode.Name = newName;
                    return true;
                }
                catch
                {
                }
            }

            return false;
        
            }}

        private static string FormatGridDouble(double value)
        {
            using (AppLogger.Scope("FormatGridDouble"))
            {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        
            }}

        private static bool TryParseGridDouble(object value, out double result)
        {
            using (AppLogger.Scope("TryParseGridDouble"))
            {
            result = 0;
            string text = Convert.ToString(value);

            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            text = text.Trim();

            if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out result))
            {
                return true;
            }

            text = text.Replace(',', '.');
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
        
            }}

        private class BrowserTreeExport
        {
            public string Format { get; set; }
            public string Version { get; set; }
            public string ExportedAt { get; set; }
            public string DocumentDisplayName { get; set; }
            public string DocumentFullFileName { get; set; }
            public string BrowserPaneName { get; set; }
            public string LengthUnits { get; set; }
            public BrowserTreeNode Root { get; set; }
        }

        private class BrowserTreeNode
        {
            public BrowserTreeNode()
            {
                using (AppLogger.Scope("BrowserTreeNode"))
                {
                Children = new List<BrowserTreeNode>();
                ObjectKind = string.Empty;
            
                }}

            public string Name { get; set; }
            public string ObjectKind { get; set; }
            public bool HasCenter { get; set; }
            public double X { get; set; }
            public double Y { get; set; }
            public double Z { get; set; }
            public List<BrowserTreeNode> Children { get; private set; }
        }

        private class BrowserTreeGridItem
        {
            public BrowserNode Node { get; set; }
            public object NativeObject { get; set; }
            public int Depth { get; set; }
            public string Name { get; set; }
            public string OriginalName { get; set; }
            public string ObjectKind { get; set; }
            public bool HasCenter { get; set; }
            public double X { get; set; }
            public double Y { get; set; }
            public double Z { get; set; }
            public bool CanMove { get; set; }
            public bool CanRename { get; set; }
        }

        private class NodeCounter
        {
            public NodeCounter(int maxCount)
            {
                using (AppLogger.Scope("NodeCounter"))
                {
                MaxCount = maxCount;
            
                }}

            public int Count { get; set; }
            public int MaxCount { get; private set; }
        }

        private static BrowserPane GetModelBrowserPane(PartDocument partDoc)
        {
            using (AppLogger.Scope("GetModelBrowserPane"))
            {
            if (partDoc == null)
            {
                return null;
            }

            dynamic panes = null;

            try
            {
                panes = partDoc.BrowserPanes;
            }
            catch
            {
                return null;
            }

            // In English Inventor the model browser pane is normally "Model".
            // In localized Inventor versions the visible name can be localized,
            // so try common names first, then fall back to ActivePane and finally
            // enumerate all browser panes.
            string[] preferredNames = new string[]
            {
                "Model",
                "Модель",
                "Modell",
                "Modelo",
                "Modèle"
            };

            foreach (string paneName in preferredNames)
            {
                BrowserPane paneByName = TryGetBrowserPaneByName(panes, paneName);

                if (IsUsableBrowserPane(paneByName))
                {
                    return paneByName;
                }
            }

            try
            {
                BrowserPane activePane = (BrowserPane)panes.ActivePane;

                if (IsUsableBrowserPane(activePane))
                {
                    return activePane;
                }
            }
            catch
            {
            }

            try
            {
                int count = (int)panes.Count;

                for (int i = 1; i <= count; i++)
                {
                    BrowserPane paneByIndex = null;

                    try
                    {
                        paneByIndex = (BrowserPane)panes.Item(i);
                    }
                    catch
                    {
                        try
                        {
                            paneByIndex = (BrowserPane)panes[i];
                        }
                        catch
                        {
                            paneByIndex = null;
                        }
                    }

                    if (IsUsableBrowserPane(paneByIndex))
                    {
                        return paneByIndex;
                    }
                }
            }
            catch
            {
            }

            return null;
        
            }}

        private static BrowserPane TryGetBrowserPaneByName(dynamic panes, string paneName)
        {
            using (AppLogger.Scope("TryGetBrowserPaneByName"))
            {
            if (panes == null || string.IsNullOrEmpty(paneName))
            {
                return null;
            }

            try
            {
                return (BrowserPane)panes.Item(paneName);
            }
            catch
            {
                try
                {
                    return (BrowserPane)panes[paneName];
                }
                catch
                {
                    return null;
                }
            }
        
            }}

        private static bool IsUsableBrowserPane(BrowserPane pane)
        {
            using (AppLogger.Scope("IsUsableBrowserPane"))
            {
            if (pane == null)
            {
                return false;
            }

            try
            {
                BrowserNode topNode = pane.TopNode;
                return topNode != null;
            }
            catch
            {
                return false;
            }
        
            }}

        private static string GetBrowserPaneDebugList(PartDocument partDoc)
        {
            using (AppLogger.Scope("GetBrowserPaneDebugList"))
            {
            if (partDoc == null)
            {
                return "partDoc is null";
            }

            try
            {
                dynamic panes = partDoc.BrowserPanes;
                int count = (int)panes.Count;
                StringBuilder sb = new StringBuilder();

                for (int i = 1; i <= count; i++)
                {
                    try
                    {
                        BrowserPane pane = (BrowserPane)panes.Item(i);
                        string name = "";

                        try { name = pane.Name; } catch { name = "<no name>"; }

                        sb.AppendLine(i.ToString() + ": " + name);
                    }
                    catch (Exception ex)
                    {
                        sb.AppendLine(i.ToString() + ": <error> " + ex.Message);
                    }
                }

                if (sb.Length == 0)
                {
                    return "BrowserPanes collection is empty";
                }

                return sb.ToString();
            }
            catch (Exception ex)
            {
                return ex.ToString();
            }
        
            }}

        private static bool TryGetBrowserNodeFromObject(BrowserPane modelPane, object nativeObject, out BrowserNode node)
        {
            using (AppLogger.Scope("TryGetBrowserNodeFromObject"))
            {
            node = null;

            if (modelPane == null || nativeObject == null)
            {
                return false;
            }

            try
            {
                node = modelPane.GetBrowserNodeFromObject(nativeObject);
                return node != null;
            }
            catch
            {
                try
                {
                    dynamic dynPane = modelPane;
                    node = (BrowserNode)dynPane.GetBrowserNodeFromObject(nativeObject);
                    return node != null;
                }
                catch
                {
                    node = null;
                    return false;
                }
            }
        
            }}

        private class BodyListItem
        {
            public BodyListItem(SurfaceBody body, string displayName, IntPtr identityKey)
            {
                using (AppLogger.Scope("BodyListItem"))
                {
                Body = body;
                DisplayName = displayName;
                IdentityKey = identityKey;
            
                }}

            public SurfaceBody Body { get; private set; }
            public string DisplayName { get; private set; }
            public IntPtr IdentityKey { get; private set; }

            public override string ToString()
            {
                using (AppLogger.Scope("ToString"))
                {
                return DisplayName;
            
                }}
        }

        private class FeatureListItem
        {
            public FeatureListItem(object feature, string displayName, IntPtr identityKey)
            {
                using (AppLogger.Scope("FeatureListItem"))
                {
                Feature = feature;
                DisplayName = displayName;
                IdentityKey = identityKey;
            
                }}

            public object Feature { get; private set; }
            public string DisplayName { get; private set; }
            public IntPtr IdentityKey { get; private set; }

            public override string ToString()
            {
                using (AppLogger.Scope("ToString"))
                {
                return DisplayName;
            
                }}
        }

        private class BoxLimits
        {
            public bool HasValue { get; private set; }

            private double _minX;
            private double _minY;
            private double _minZ;
            private double _maxX;
            private double _maxY;
            private double _maxZ;

            public void Include(Box box)
            {
                using (AppLogger.Scope("Include"))
                {
                Point min = box.MinPoint;
                Point max = box.MaxPoint;

                if (!HasValue)
                {
                    _minX = min.X;
                    _minY = min.Y;
                    _minZ = min.Z;
                    _maxX = max.X;
                    _maxY = max.Y;
                    _maxZ = max.Z;
                    HasValue = true;
                    return;
                }

                _minX = Math.Min(_minX, min.X);
                _minY = Math.Min(_minY, min.Y);
                _minZ = Math.Min(_minZ, min.Z);
                _maxX = Math.Max(_maxX, max.X);
                _maxY = Math.Max(_maxY, max.Y);
                _maxZ = Math.Max(_maxZ, max.Z);
            
                }}

            public bool Intersects(Box box, double tolerance)
            {
                using (AppLogger.Scope("Intersects"))
                {
                Point min = box.MinPoint;
                Point max = box.MaxPoint;

                return !(max.X < _minX - tolerance || min.X > _maxX + tolerance ||
                         max.Y < _minY - tolerance || min.Y > _maxY + tolerance ||
                         max.Z < _minZ - tolerance || min.Z > _maxZ + tolerance);
            
                }}

            public bool Contains(Box box, double tolerance)
            {
                using (AppLogger.Scope("Contains"))
                {
                Point min = box.MinPoint;
                Point max = box.MaxPoint;

                return min.X >= _minX - tolerance && max.X <= _maxX + tolerance &&
                       min.Y >= _minY - tolerance && max.Y <= _maxY + tolerance &&
                       min.Z >= _minZ - tolerance && max.Z <= _maxZ + tolerance;
            
                }}
        }

        private static SurfaceBody GetSurfaceBodyFromSelectedObject(object selectedObject)
        {
            using (AppLogger.Scope("GetSurfaceBodyFromSelectedObject"))
            {
            SurfaceBody body = selectedObject as SurfaceBody;
            if (body != null)
            {
                return body;
            }

            Face face = selectedObject as Face;
            if (face != null)
            {
                return face.SurfaceBody;
            }

            // Extra fallback for different Inventor Interop wrappers.
            // Some selected objects expose SurfaceBody but do not cast directly to Face here.
            try
            {
                dynamic dynObj = selectedObject;
                return dynObj.SurfaceBody as SurfaceBody;
            }
            catch
            {
                return null;
            }
        
            }}

        private static IntPtr GetComIdentityKey(object comObject)
        {
            using (AppLogger.Scope("GetComIdentityKey"))
            {
            if (comObject == null)
            {
                return IntPtr.Zero;
            }

            IntPtr unknown = IntPtr.Zero;

            try
            {
                unknown = Marshal.GetIUnknownForObject(comObject);
                return unknown;
            }
            catch
            {
                return IntPtr.Zero;
            }
            finally
            {
                if (unknown != IntPtr.Zero)
                {
                    Marshal.Release(unknown);
                }
            }
        
            }}

        private static bool AttributeSetNameIsUsed(AttributeSets attributeSets, string name)
        {
            using (AppLogger.Scope("AttributeSetNameIsUsed"))
            {
            // Late binding keeps this C# conversion compatible with Inventor Interop versions
            // where the VB call NameIsUsed("...") appears differently in C#.
            dynamic sets = attributeSets;
            return sets.NameIsUsed(name);
        
            }}
    }
}
