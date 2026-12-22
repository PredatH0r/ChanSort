using System;
using System.Text;
using System.Windows.Forms;
using DevExpress.XtraEditors;
using DevExpress.XtraGrid.Views.Base;

namespace ChanSort.Ui
{
  public partial class CharsetForm : XtraForm
  {
    private readonly Encoding initialEncoding;
    private Encoding currentEncoding;

    public EventHandler<EncodingChangedEventArgs> EncodingChanged;

    public CharsetForm(Encoding encoding)
    {
      initialEncoding = encoding;
      InitializeComponent();
    }

    public Encoding Encoding 
    { 
      get { return currentEncoding; }
    }

    private void SelectEncoding(Encoding encoding)
    {
      var encodings = Encoding.GetEncodings();
      for (int i = 0; i < encodings.Length; i++)
      {
        if (encodings[i].Name == encoding.WebName)
        {
          gvCharset.FocusedRowHandle = i;
          gvCharset.MakeRowVisible(i);
        }
      }      
    }

    private void RaiseEncodingChanged()
    {
      if (EncodingChanged != null)
        EncodingChanged(this, new EncodingChangedEventArgs(currentEncoding));      
    }

    private void CharsetForm_Load(object sender, EventArgs e)
    {
      var encodings = Encoding.GetEncodings();
      gcCharset.DataSource = encodings;
    }

    protected override void OnShown(EventArgs e)
    {
      base.OnShown(e);
      SelectEncoding(initialEncoding);
    }

    private void gvCharset_FocusedRowChanged(object sender, FocusedRowChangedEventArgs e)
    {
      var encodingInfo = (EncodingInfo) gvCharset.GetFocusedRow();
      if (encodingInfo == null)
        return;
      currentEncoding = Encoding.GetEncoding(encodingInfo.Name);
      RaiseEncodingChanged();
    }

    private void gvCharset_RowClick(object sender, DevExpress.XtraGrid.Views.Grid.RowClickEventArgs e)
    {
      if (e.Clicks == 2 && gvCharset.IsDataRow(e.RowHandle))
        DialogResult = DialogResult.OK;
    }

    private void btnMyCountry_Click(object sender, EventArgs e)
    {
      SelectEncoding(Encoding.Default);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
      base.OnFormClosing(e);
      if (DialogResult != DialogResult.OK)
      {
        // restore initial encoding
        currentEncoding = initialEncoding;
        RaiseEncodingChanged();
      }
    }
  }

  #region class EncodingChangedEventArgs
  public class EncodingChangedEventArgs : EventArgs
  {
    public readonly Encoding Encoding;

    public EncodingChangedEventArgs(Encoding encoding)
    {
      this.Encoding = encoding;
    }
  }
  #endregion
}