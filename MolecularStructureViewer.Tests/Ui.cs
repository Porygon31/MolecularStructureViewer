using System.Runtime.ExceptionServices;

namespace MolecularStructureViewer.Tests
{
    internal static class Ui
    {
        // Une vraie boucle de messages est nécessaire : DoEvents retire le contexte qui ramène les await sur l’interface.
        internal static void Run(Form form, Func<Task> body)
        {
            Exception? failure = null;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-5000, -5000);
            form.ShowInTaskbar = false;
            form.Shown += async (_, _) =>
            {
                try
                {
                    await body();
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    form.Close();
                }
            };
            Application.Run(form);
            if (failure is not null)
            {
                ExceptionDispatchInfo.Throw(failure);
            }
        }

        internal static async Task WaitUntil(Func<bool> condition)
        {
            for (int i = 0; i < 500 && !condition(); i++)
            {
                await Task.Delay(20);
            }
            Assert.IsTrue(condition(), "Délai dépassé.");
        }
    }
}
