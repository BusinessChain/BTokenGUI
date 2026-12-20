using System.Collections.Generic;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using BTokenGUI.Models;

namespace BTokenGUI.Views;

public partial class CustomTokensIssuedView : UserControl
{
  public CustomTokensIssuedView()
  {
    InitializeComponent();
  }

  async void ChooseContract(object sender, RoutedEventArgs e)
  {
    IReadOnlyList<IStorageFile> files = await TopLevel.GetTopLevel(this).StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
    {
      Title = "Choose the redemption contract",
      AllowMultiple = false
    });

    if (files.Count == 0)
      return;

    await using Stream stream = await files[0].OpenReadAsync();

    await ((CustomTokensIssued)DataContext).LoadContract(stream, files[0].Name);
  }
}
