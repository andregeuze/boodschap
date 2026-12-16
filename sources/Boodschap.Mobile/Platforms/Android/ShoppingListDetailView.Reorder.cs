using System.Runtime.CompilerServices;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.Views;
using Boodschap.Mobile.Presentation.ViewModels;
using NativeColor = Android.Graphics.Color;
using NativePaint = Android.Graphics.Paint;
using NativeRect = Android.Graphics.Rect;
using NativeView = Android.Views.View;

namespace Boodschap.Mobile.Presentation.Views;

public partial class ShoppingListDetailView
{
	private readonly ConditionalWeakTable<NativeView, ImageButton> reorderGrips = new();
	private readonly ConditionalWeakTable<NativeView, Border> swipeSurfaces = new();
	private GripPress? reorderPress;
	private SwipePress? swipePress;
	private ShoppingItemViewModel? selectedItem;
	private ShoppingItemViewModel? dropTarget;
	private bool isSavingOrder;

	protected override void OnPropertyChanged(string? propertyName = null)
	{
		base.OnPropertyChanged(propertyName);
		if (propertyName == nameof(IsVisible) && !IsVisible)
		{
			EndPress();
			ClearSelection();
			EndSwipe(commit: false);
			if (BindingContext is ShoppingListDetailViewModel detail)
			{
				detail.CloseSwipeActions();
			}
		}
	}

	private void HandleSwipeSurfaceHandlerChanged(object? sender, EventArgs e)
	{
		if (sender is Border { Handler.PlatformView: NativeView nativeSurface } surface)
		{
			swipeSurfaces.Add(nativeSurface, surface);
			nativeSurface.Touch += HandleSwipeTouch;
		}
	}

	private void HandleSwipeSurfaceHandlerChanging(object? sender, HandlerChangingEventArgs e)
	{
		if (e.OldHandler?.PlatformView is NativeView nativeSurface &&
			swipeSurfaces.TryGetValue(nativeSurface, out _))
		{
			swipeSurfaces.Remove(nativeSurface);
			nativeSurface.Touch -= HandleSwipeTouch;
			if (swipePress?.Surface == nativeSurface)
			{
				EndSwipe(commit: false);
			}
		}
	}

	private void HandleSwipeTouch(object? sender, NativeView.TouchEventArgs e)
	{
		if (sender is not NativeView nativeSurface || e.Event is not { } motion)
		{
			return;
		}

		if (motion.ActionMasked == MotionEventActions.Down)
		{
			if (swipePress is null &&
				swipeSurfaces.TryGetValue(nativeSurface, out var surface) &&
				surface.BindingContext is ShoppingItemViewModel item &&
				BindingContext is ShoppingListDetailViewModel detail)
			{
				detail.CloseSwipeActions(item);
				var density = nativeSurface.Resources?.DisplayMetrics?.Density ?? 1;
				swipePress = new SwipePress(nativeSurface, item, motion.RawX, motion.RawY, item.ActionSurfaceTranslationX, density);
			}

			return;
		}

		if (swipePress is not { } press || press.Surface != nativeSurface)
		{
			return;
		}

		switch (motion.ActionMasked)
		{
			case MotionEventActions.Move:
				var dx = motion.RawX - press.StartX;
				var dy = motion.RawY - press.StartY;
				if (!press.IsHorizontalSwipe)
				{
					var slop = nativeSurface.Context is { } context
						? ViewConfiguration.Get(context)?.ScaledTouchSlop ?? press.Pixels(5)
						: press.Pixels(5);
					if (dx * dx + dy * dy < slop * slop)
					{
						return;
					}

					if (Math.Abs(dx) <= Math.Abs(dy))
					{
						swipePress = null;
						return;
					}

					press.IsHorizontalSwipe = true;
					nativeSurface.Parent?.RequestDisallowInterceptTouchEvent(true);
				}

				e.Handled = true;
				if (BindingContext is ShoppingListDetailViewModel detail)
				{
					detail.UpdateItemSwipe(press.Item, press.StartTranslation + dx / press.Density);
				}

				break;
			case MotionEventActions.Up:
				if (!press.IsHorizontalSwipe)
				{
					swipePress = null;
					return;
				}

				e.Handled = true;
				EndSwipe(commit: true);
				break;
			case MotionEventActions.Cancel:
			case MotionEventActions.PointerDown:
				e.Handled = press.IsHorizontalSwipe;
				EndSwipe(commit: false);
				break;
		}
	}

	private void EndSwipe(bool commit)
	{
		if (swipePress is not { } press)
		{
			return;
		}

		swipePress = null;
		press.Surface.Parent?.RequestDisallowInterceptTouchEvent(false);
		var translation = commit ? press.Item.ActionSurfaceTranslationX : press.StartTranslation;
		if (BindingContext is ShoppingListDetailViewModel detail)
		{
			detail.SetItemSwipeOpen(
				press.Item,
				translation < -ShoppingListDetailViewModel.ItemActionRevealWidth / 2);
		}
	}

	private void HandleGripHandlerChanged(object? sender, EventArgs e)
	{
		if (sender is ImageButton { Handler.PlatformView: NativeView nativeGrip } grip)
		{
			reorderGrips.Add(nativeGrip, grip);
			nativeGrip.Touch += HandleGripTouch;
			nativeGrip.KeyPress += HandleGripKey;
		}
	}

	private void HandleGripHandlerChanging(object? sender, HandlerChangingEventArgs e)
	{
		if (e.OldHandler?.PlatformView is NativeView nativeGrip && reorderGrips.TryGetValue(nativeGrip, out var grip))
		{
			reorderGrips.Remove(nativeGrip);
			nativeGrip.Touch -= HandleGripTouch;
			nativeGrip.KeyPress -= HandleGripKey;
			if (reorderPress?.Grip == nativeGrip)
			{
				EndPress();
			}

			if (selectedItem is not null && grip.BindingContext == selectedItem)
			{
				ClearSelection();
			}
		}
	}

	private async void HandleGripTouch(object? sender, NativeView.TouchEventArgs e)
	{
		if (sender is not NativeView nativeGrip || e.Event is not { } motion)
		{
			return;
		}

		if (motion.ActionMasked == MotionEventActions.Down)
		{
			if (!isSavingOrder && reorderPress is null &&
				reorderGrips.TryGetValue(nativeGrip, out var grip) &&
				grip is { BindingContext: ShoppingItemViewModel item, Parent.Parent: Border { Handler.PlatformView: NativeView row } } &&
				row.RootView is { } root)
			{
				reorderPress = new(nativeGrip, row, root, item, motion.RawX, motion.RawY, motion.GetToolType(0));
				nativeGrip.Parent?.RequestDisallowInterceptTouchEvent(true);
			}

			return;
		}

		if (reorderPress is not { } press || press.Grip != nativeGrip)
		{
			return;
		}

		switch (motion.ActionMasked)
		{
			case MotionEventActions.Move:
				if (press.Preview is null)
				{
					var dx = motion.RawX - press.StartX;
					var dy = motion.RawY - press.StartY;
					var slop = nativeGrip.Context is { } context
						? ViewConfiguration.Get(context)?.ScaledTouchSlop ?? press.Pixels(5)
						: press.Pixels(5);
					if (dx * dx + dy * dy < slop * slop || press.Row.Width <= 0 || press.Row.Height <= 0)
					{
						return;
					}

					ClearSelection();
					press.BeginPreview();
				}

				e.Handled = true;
				press.MovePreview(motion.RawX, motion.RawY);
				ShowTarget(FindTarget(press, motion.RawX, motion.RawY));
				break;
			case MotionEventActions.Up:
				if (press.Preview is not null)
				{
					e.Handled = true;
					var target = FindTarget(press, motion.RawX, motion.RawY);
					EndPress();
					if (target is not null)
					{
						await CommitReorderAsync(press.Item, target);
					}
					else
					{
						Announce("Shopping.ReorderCancelled");
					}
				}
				else
				{
					EndPress();
				}

				break;
			case MotionEventActions.Cancel:
			case MotionEventActions.PointerDown:
				e.Handled = press.Preview is not null;
				EndPress();
				break;
		}
	}

	private ShoppingItemViewModel? FindTarget(GripPress press, float screenX, float screenY)
	{
		var rows = press.Item.IsDone ? DoneRows : OpenRows;
		if (!IsVisible || !rows.IsVisible)
		{
			return null;
		}

		using var bounds = new NativeRect();
		var x = (int)(screenX - press.RootLocation[0]);
		var y = (int)(screenY - press.RootLocation[1]);
		foreach (var child in rows.Children)
		{
			if (child is VisualElement { BindingContext: ShoppingItemViewModel item, Handler.PlatformView: NativeView row } &&
				item != press.Item && row.GetGlobalVisibleRect(bounds) && bounds.Contains(x, y))
			{
				return item;
			}
		}

		return null;
	}

	private void EndPress()
	{
		if (reorderPress is not { } press)
		{
			return;
		}

		reorderPress = null;
		press.Grip.Parent?.RequestDisallowInterceptTouchEvent(false);
		if (press.Preview is { } preview)
		{
			press.Grip.Pressed = false;
			press.Root.Overlay?.Remove(preview);
			preview.Dispose();
			press.Item.IsReorderSource = false;
			ShowTarget(null);
		}
	}

	private void ShowTarget(ShoppingItemViewModel? item)
	{
		if (dropTarget == item)
		{
			return;
		}

		if (dropTarget is not null)
		{
			dropTarget.IsReorderTarget = false;
		}

		dropTarget = item;
		if (dropTarget is not null)
		{
			dropTarget.IsReorderTarget = true;
		}
	}

	private void ClearSelection()
	{
		if (selectedItem is not null)
		{
			selectedItem.IsReorderSelected = false;
			selectedItem = null;
		}

		ShowTarget(null);
	}

	private async void HandleGripClicked(object? sender, EventArgs e)
	{
		if (isSavingOrder || reorderPress?.Preview is not null ||
			sender is not ImageButton { BindingContext: ShoppingItemViewModel item })
		{
			return;
		}

		if (selectedItem is { } source)
		{
			var target = item == source ? dropTarget ?? source : item;
			ClearSelection();
			if (source != target && source.IsDone == target.IsDone)
			{
				await CommitReorderAsync(source, target);
			}
			else
			{
				Announce("Shopping.ReorderCancelled");
			}
		}
		else
		{
			selectedItem = item;
			item.IsReorderSelected = true;
			Announce("Shopping.ReorderPicked", item.Name);
		}
	}

	private void HandleGripKey(object? sender, NativeView.KeyEventArgs e)
	{
		if (e.Event?.Action != KeyEventActions.Down)
		{
			return;
		}

		if (e.KeyCode == Keycode.Escape && (selectedItem is not null || reorderPress is not null))
		{
			e.Handled = true;
			EndPress();
			ClearSelection();
			Announce("Shopping.ReorderCancelled");
			return;
		}

		if (e.KeyCode is not (Keycode.DpadUp or Keycode.DpadDown) || selectedItem is not { } source ||
			BindingContext is not ShoppingListDetailViewModel detail ||
			sender is not NativeView nativeGrip || !reorderGrips.TryGetValue(nativeGrip, out var grip) ||
			grip.BindingContext != source)
		{
			return;
		}

		var group = source.IsDone ? detail.DoneItems : detail.OpenItems;
		var index = group.IndexOf(dropTarget ?? source);
		if (index >= 0)
		{
			e.Handled = true;
			var nextIndex = Math.Clamp(index + (e.KeyCode == Keycode.DpadUp ? -1 : 1), 0, group.Count - 1);
			var target = group[nextIndex];
			ShowTarget(target == source ? null : target);
			Announce("Shopping.ReorderDestination", target.Name, nextIndex + 1, group.Count);
		}
	}

	private async Task CommitReorderAsync(ShoppingItemViewModel source, ShoppingItemViewModel target)
	{
		if (BindingContext is not ShoppingListDetailViewModel detail || isSavingOrder)
		{
			return;
		}

		var group = source.IsDone ? detail.DoneItems : detail.OpenItems;
		var expectedIndex = group.IndexOf(target);
		if (expectedIndex < 0 || !group.Contains(source))
		{
			return;
		}

		isSavingOrder = true;
		try
		{
			await detail.ReorderItemAsync(source, target);
			if (IsVisible && group.ElementAtOrDefault(expectedIndex)?.Item.Id == source.Item.Id)
			{
				FocusReorderedGrip(source);
				Announce("Shopping.ReorderMoved", source.Name, expectedIndex + 1, group.Count);
			}
		}
		finally
		{
			isSavingOrder = false;
		}
	}

	private void FocusReorderedGrip(ShoppingItemViewModel source)
	{
		// Reordering can replace the row and dispose its old Android view.
		var rows = source.IsDone ? DoneRows : OpenRows;
		foreach (var child in rows.Children)
		{
			if (child is VisualElement { BindingContext: ShoppingItemViewModel item } row &&
				item.Item.Id == source.Item.Id &&
				row.FindByName("ReorderGrip") is ImageButton { Handler.PlatformView: NativeView nativeGrip } grip &&
				nativeGrip.PeerReference.IsValid && nativeGrip.IsAttachedToWindow)
			{
				grip.Focus();
				return;
			}
		}
	}

	private void Announce(string key, params object[] arguments)
	{
		if (BindingContext is ShoppingListDetailViewModel detail)
		{
			SemanticScreenReader.Default.Announce(detail.ReorderMessage(key, arguments));
		}
	}

	private sealed class SwipePress(
		NativeView surface,
		ShoppingItemViewModel item,
		float startX,
		float startY,
		double startTranslation,
		float density)
	{
		public NativeView Surface { get; } = surface;
		public ShoppingItemViewModel Item { get; } = item;
		public float StartX { get; } = startX;
		public float StartY { get; } = startY;
		public double StartTranslation { get; } = startTranslation;
		public float Density { get; } = density;
		public bool IsHorizontalSwipe { get; set; }

		public float Pixels(int dp) => (float)MathF.Round(dp * Density);
	}

	private sealed class GripPress(
		NativeView grip, NativeView row, NativeView root, ShoppingItemViewModel item,
		float startX, float startY, MotionEventToolType toolType)
	{
		private readonly float density = row.Resources?.DisplayMetrics?.Density ?? 1;
		private int offsetX;

		public NativeView Grip { get; } = grip;
		public NativeView Row { get; } = row;
		public NativeView Root { get; } = root;
		public ShoppingItemViewModel Item { get; } = item;
		public float StartX { get; } = startX;
		public float StartY { get; } = startY;
		public int[] RootLocation { get; } = new int[2];
		public BitmapDrawable? Preview { get; private set; }

		public int Pixels(int dp) => (int)MathF.Round(dp * density);

		public void BeginPreview()
		{
			Root.GetLocationOnScreen(RootLocation);
			var rowLocation = new int[2];
			Row.GetLocationOnScreen(rowLocation);
			offsetX = (int)StartX - rowLocation[0];
			var inset = Pixels(24);
			using var bitmap = Bitmap.CreateBitmap(Row.Width + 2 * inset, Row.Height + 2 * inset, Bitmap.Config.Argb8888!)!;
			using var canvas = new Canvas(bitmap);
			using var brush = new NativePaint(PaintFlags.AntiAlias);
			var radius = Pixels(24);
			canvas.Translate(inset, inset);
			brush.Color = new NativeColor(23, 23, 23);
			brush.SetShadowLayer(Pixels(12), 0, Pixels(8), new NativeColor(0, 0, 0, 166));
			canvas.DrawRoundRect(0, 0, Row.Width, Row.Height, radius, radius, brush);
			Row.Draw(canvas);
			brush.ClearShadowLayer();
			brush.SetStyle(NativePaint.Style.Stroke);
			brush.StrokeWidth = Pixels(2);
			brush.Color = new NativeColor(52, 211, 153);
			canvas.DrawRoundRect(0, 0, Row.Width, Row.Height, radius, radius, brush);
			Preview = new BitmapDrawable(Row.Resources, bitmap);
			Root.Overlay?.Add(Preview);
			Item.IsReorderSource = true;
		}

		public void MovePreview(float x, float y)
		{
			using var visible = new NativeRect();
			Root.GetWindowVisibleDisplayFrame(visible);
			var inset = Pixels(24);
			var margin = Pixels(8);
			var gap = toolType == MotionEventToolType.Mouse ? margin : inset;
			var above = (int)y - Row.Height - gap;
			var left = Math.Max(visible.Left + margin, Math.Min((int)x - offsetX, visible.Right - Row.Width - margin));
			var top = Math.Max(visible.Top + margin,
				Math.Min(above >= visible.Top + margin ? above : (int)y + gap, visible.Bottom - Row.Height - margin));
			var overlayX = left - RootLocation[0];
			var overlayY = top - RootLocation[1];
			Preview?.SetBounds(overlayX - inset, overlayY - inset, overlayX + Row.Width + inset, overlayY + Row.Height + inset);
			Preview?.InvalidateSelf();
		}
	}
}
