#import "native_window.h"
#import <IOSurface/IOSurface.h>
#import <QuartzCore/QuartzCore.h>
#import <Metal/Metal.h>

#include <map>
#include <string>

#define IXEN_POINTER_MOVE 0
#define IXEN_POINTER_DOWN 1
#define IXEN_POINTER_UP 2
#define IXEN_POINTER_LEAVE 3
#define IXEN_POINTER_CAPTURELOST 4

#define IXEN_BUTTON_NONE 0
#define IXEN_BUTTON_LEFT 1
#define IXEN_BUTTON_MIDDLE 2
#define IXEN_BUTTON_RIGHT 3

#define IXEN_KEY_DOWN 0
#define IXEN_KEY_UP 1
#define IXEN_KEY_CHAR 2

#define IXEN_IME_UPDATE 0
#define IXEN_IME_COMMIT 1
#define IXEN_IME_CANCEL 2
#define IXEN_IME_FINISH 3

#define IXEN_DRAG_OVER 0
#define IXEN_DRAG_LEAVE 1

#define IXEN_MOD_SHIFT 1
#define IXEN_MOD_CONTROL 2
#define IXEN_MOD_ALT 4
#define IXEN_MOD_META 8

#define IXEN_CURSOR_DEFAULT 0
#define IXEN_CURSOR_HAND 1
#define IXEN_CURSOR_TEXT 2
#define IXEN_CURSOR_WAIT 3
#define IXEN_CURSOR_CROSSHAIR 4
#define IXEN_CURSOR_RESIZE_H 5
#define IXEN_CURSOR_RESIZE_V 6
#define IXEN_CURSOR_RESIZE_DIAGONAL_UP 7
#define IXEN_CURSOR_RESIZE_DIAGONAL_DOWN 8
#define IXEN_CURSOR_MOVE 9
#define IXEN_CURSOR_NOT_ALLOWED 10
#define IXEN_CURSOR_HELP 11
#define IXEN_CURSOR_PROGRESS 12
#define IXEN_CURSOR_HIDDEN 13
#define IXEN_CURSOR_DROP 14
#define IXEN_CURSOR_NO_DROP 15

#define IXEN_AXA_INVOKE 1
#define IXEN_AXA_FOCUS 2
#define IXEN_AXA_SETVALUE 4

#define IXEN_AXS_FOCUSED 2
#define IXEN_AXS_DISABLED 64
#define IXEN_AXS_SELECTED 256

#define IXEN_AXN_VALUE 0
#define IXEN_AXN_TITLE 1
#define IXEN_AXN_FOCUS 2
#define IXEN_AXN_LAYOUT 3
#define IXEN_AXN_ANNOUNCE 4
#define IXEN_AXN_ANNOUNCE_URGENT 5

#define NOTCH_PER_POINT 1
#define NOTCH_PER_LINE 10

using namespace IxenMacNative;

static int ModifiersOf(NSEventModifierFlags flags)
{
    int modifiers = 0;

    if (flags & NSEventModifierFlagShift)
    {
        modifiers |= IXEN_MOD_SHIFT;
    }

    if (flags & NSEventModifierFlagControl)
    {
        modifiers |= IXEN_MOD_CONTROL;
    }

    if (flags & NSEventModifierFlagOption)
    {
        modifiers |= IXEN_MOD_ALT;
    }

    if (flags & NSEventModifierFlagCommand)
    {
        modifiers |= IXEN_MOD_META;
    }

    return modifiers;
}

static const int LetterCodes[26] =
{
    0x00, 0x0B, 0x08, 0x02, 0x0E, 0x03, 0x05, 0x04, 0x22, 0x26, 0x28, 0x25, 0x2E,
    0x2D, 0x1F, 0x23, 0x0C, 0x0F, 0x01, 0x11, 0x20, 0x09, 0x0D, 0x07, 0x10, 0x06
};

static int KeyCodeOf(NSEvent* event)
{
    NSString* plain = [event charactersIgnoringModifiers];

    if (plain != nil && [plain length] == 1)
    {
        unichar unit = [plain characterAtIndex:0];

        if (unit >= 'A' && unit <= 'Z')
        {
            return LetterCodes[unit - 'A'];
        }

        if (unit >= 'a' && unit <= 'z')
        {
            return LetterCodes[unit - 'a'];
        }
    }

    return (int)[event keyCode];
}

@interface IxenAccessibleElement : NSAccessibilityElement
{
@public
    NativeWindow* owner;
    int identifier;
    int parent;
    int actions;
    int toggle;
    BOOL focused;
    NSString* text;
}

- (BOOL)send:(int)action value:(const char*)value;

@end

@implementation IxenAccessibleElement

- (BOOL)send:(int)action value:(const char*)value
{
    if (owner == nullptr || owner->accessibilityCallBack == nullptr)
    {
        return NO;
    }

    return owner->accessibilityCallBack(identifier, action, value) != 0;
}

- (id)accessibilityValue
{
    if (toggle >= 0)
    {
        return [NSNumber numberWithInt:toggle];
    }

    return text;
}

- (BOOL)isAccessibilityFocused
{
    return focused;
}

- (void)setAccessibilityFocused:(BOOL)value
{
    if (value)
    {
        [self send:IXEN_AXA_FOCUS value:nullptr];
    }
}

- (void)setAccessibilityValue:(id)value
{
    NSString* written = [value isKindOfClass:[NSString class]]
        ? (NSString*)value
        : [value description];

    [self send:IXEN_AXA_SETVALUE value:written == nil ? "" : [written UTF8String]];
}

- (BOOL)accessibilityPerformPress
{
    return [self send:IXEN_AXA_INVOKE value:nullptr];
}

- (BOOL)isAccessibilitySelectorAllowed:(SEL)selector
{
    if (selector == @selector(accessibilityPerformPress))
    {
        return (actions & IXEN_AXA_INVOKE) != 0;
    }

    if (selector == @selector(setAccessibilityFocused:))
    {
        return (actions & IXEN_AXA_FOCUS) != 0;
    }

    if (selector == @selector(setAccessibilityValue:))
    {
        return (actions & IXEN_AXA_SETVALUE) != 0;
    }

    return [super isAccessibilitySelectorAllowed:selector];
}

@end

static NSMutableDictionary* AccessibilityNodes(NativeWindow* window, bool create)
{
    if (window == nullptr)
    {
        return nil;
    }

    if (window->accessibilityNodes == nullptr)
    {
        if (!create)
        {
            return nil;
        }

        window->accessibilityNodes = (void*)CFBridgingRetain([NSMutableDictionary dictionary]);
    }

    return (__bridge NSMutableDictionary*)window->accessibilityNodes;
}

static IxenAccessibleElement* AccessibilityElement(NativeWindow* window, int identifier)
{
    NSMutableDictionary* nodes = AccessibilityNodes(window, false);

    return nodes == nil ? nil : [nodes objectForKey:[NSNumber numberWithInt:identifier]];
}

static IxenAccessibleElement* AccessibilityFocus(NativeWindow* window)
{
    NSMutableDictionary* nodes = AccessibilityNodes(window, false);

    if (nodes == nil)
    {
        return nil;
    }

    for (NSNumber* key in nodes)
    {
        IxenAccessibleElement* element = [nodes objectForKey:key];

        if (element->focused)
        {
            return element;
        }
    }

    return nil;
}

@interface IxenContentView : NSView <NSTextInputClient>
{
@public
    NativeWindow* owner;
    NSTrackingArea* tracking;
    NSString* marked;
    NSRange markedSelection;
    NSCursor* current;
}

- (void)useCursor:(NSCursor*)cursor;
- (void)applyCursor;

@end

@implementation IxenContentView

- (void)viewDidChangeEffectiveAppearance
{
    [super viewDidChangeEffectiveAppearance];

    if (owner != nullptr && owner->preferencesCallBack != nullptr)
    {
        owner->preferencesCallBack();
    }
}

- (BOOL)isFlipped
{
    return YES;
}

- (BOOL)acceptsFirstResponder
{
    return YES;
}

- (void)updateTrackingAreas
{
    if (tracking != nil)
    {
        [self removeTrackingArea:tracking];
    }

    NSTrackingAreaOptions options = NSTrackingMouseMoved
        | NSTrackingMouseEnteredAndExited
        | NSTrackingCursorUpdate
        | NSTrackingActiveInKeyWindow
        | NSTrackingInVisibleRect;

    tracking = [[NSTrackingArea alloc] initWithRect:[self bounds]
                                            options:options
                                              owner:self
                                           userInfo:nil];

    [self addTrackingArea:tracking];

    [super updateTrackingAreas];
}

- (CGFloat)scale
{
    NSWindow* window = [self window];

    return window == nil ? 1.0 : [window backingScaleFactor];
}

- (void)useCursor:(NSCursor*)cursor
{
    current = cursor;

    [self applyCursor];

    [[self window] invalidateCursorRectsForView:self];
}

- (void)applyCursor
{
    if (current != nil)
    {
        [current set];
    }
}

- (void)cursorUpdate:(NSEvent*)event
{
    [self applyCursor];
}

- (void)resetCursorRects
{
    if (current != nil)
    {
        [self addCursorRect:[self bounds] cursor:current];
    }
}

- (BOOL)wantsUpdateLayer
{
    return YES;
}

- (void)updateLayer
{
    if (owner == nullptr)
    {
        return;
    }

    CGFloat scale = [self scale];
    NSRect bounds = [self bounds];

    int width = (int)(bounds.size.width * scale);
    int height = (int)(bounds.size.height * scale);

    if (owner->paintCallBack == nullptr || width <= 0 || height <= 0)
    {
        return;
    }

    if (owner->metalLayer != nullptr)
    {
        CAMetalLayer* metal = (__bridge CAMetalLayer*)owner->metalLayer;

        [CATransaction begin];
        [CATransaction setDisableActions:YES];
        metal.frame = self.layer.bounds;
        metal.contentsScale = scale;
        [CATransaction commit];

        owner->paintCallBack(width, height);
        return;
    }

    IxenMacNative::EnsureSurfaces(owner, width, height);

    int back = owner->front < 0 ? 0 : 1 - owner->front;
    IOSurfaceRef target = (IOSurfaceRef)owner->surfaces[back];

    if (target == nullptr)
    {
        return;
    }

    IOSurfaceLock(target, 0, nullptr);

    if (owner->front >= 0)
    {
        IOSurfaceRef previous = (IOSurfaceRef)owner->surfaces[owner->front];

        IOSurfaceLock(previous, kIOSurfaceLockReadOnly, nullptr);
        memcpy(IOSurfaceGetBaseAddress(target), IOSurfaceGetBaseAddress(previous),
            IOSurfaceGetBytesPerRow(target) * (size_t)height);
        IOSurfaceUnlock(previous, kIOSurfaceLockReadOnly, nullptr);
    }

    owner->frame = IOSurfaceGetBaseAddress(target);
    owner->frameRowBytes = (int)IOSurfaceGetBytesPerRow(target);

    owner->paintCallBack(width, height);

    owner->frame = nullptr;
    IOSurfaceUnlock(target, 0, nullptr);

    self.layer.contentsScale = scale;
    self.layer.contents = (__bridge id)target;
    owner->front = back;
}

- (void)sendPointer:(NSEvent*)event kind:(int)kind button:(int)button
{
    if (owner == nullptr || owner->pointerCallBack == nullptr)
    {
        return;
    }

    NSPoint point = [self convertPoint:[event locationInWindow] fromView:nil];
    CGFloat scale = [self scale];

    owner->pointerCallBack(kind, (int)(point.x * scale), (int)(point.y * scale), button);

    [self applyCursor];
}

- (void)mouseMoved:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_MOVE button:IXEN_BUTTON_NONE];
}

- (void)mouseDragged:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_MOVE button:IXEN_BUTTON_NONE];
}

- (void)rightMouseDragged:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_MOVE button:IXEN_BUTTON_NONE];
}

- (void)otherMouseDragged:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_MOVE button:IXEN_BUTTON_NONE];
}

- (void)mouseDown:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_DOWN button:IXEN_BUTTON_LEFT];
}

- (void)mouseUp:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_UP button:IXEN_BUTTON_LEFT];
}

- (void)rightMouseDown:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_DOWN button:IXEN_BUTTON_RIGHT];
}

- (void)rightMouseUp:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_UP button:IXEN_BUTTON_RIGHT];
}

- (void)otherMouseDown:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_DOWN button:IXEN_BUTTON_MIDDLE];
}

- (void)otherMouseUp:(NSEvent*)event
{
    [self sendPointer:event kind:IXEN_POINTER_UP button:IXEN_BUTTON_MIDDLE];
}

- (void)mouseExited:(NSEvent*)event
{
    if (owner != nullptr && owner->pointerCallBack != nullptr)
    {
        owner->pointerCallBack(IXEN_POINTER_LEAVE, 0, 0, IXEN_BUTTON_NONE);
    }
}

- (void)scrollWheel:(NSEvent*)event
{
    if (owner == nullptr || owner->wheelCallBack == nullptr)
    {
        return;
    }

    NSPoint point = [self convertPoint:[event locationInWindow] fromView:nil];
    CGFloat scale = [self scale];

    CGFloat deltaX = [event scrollingDeltaX];
    CGFloat deltaY = [event scrollingDeltaY];

    CGFloat factor = [event hasPreciseScrollingDeltas] ? NOTCH_PER_POINT : NOTCH_PER_LINE;

    deltaX = deltaX * factor;
    deltaY = deltaY * factor;

    if ([event isDirectionInvertedFromDevice])
    {
        deltaX = -deltaX;
        deltaY = -deltaY;
    }

    owner->wheelCallBack((int)(point.x * scale),
                         (int)(point.y * scale),
                         (int)deltaX,
                         (int)deltaY,
                         ModifiersOf([event modifierFlags]));
}

- (void)keyDown:(NSEvent*)event
{
    NSEventModifierFlags flags = [event modifierFlags];

    if (owner != nullptr && owner->keyCallBack != nullptr)
    {
        owner->keyCallBack(IXEN_KEY_DOWN,
                           KeyCodeOf(event),
                           ModifiersOf(flags),
                           [event isARepeat] ? 1 : 0);
    }

    if ((flags & NSEventModifierFlagCommand) != 0)
    {
        return;
    }

    [self interpretKeyEvents:@[ event ]];
}

- (void)keyUp:(NSEvent*)event
{
    if (owner != nullptr && owner->keyCallBack != nullptr)
    {
        owner->keyCallBack(IXEN_KEY_UP,
                           KeyCodeOf(event),
                           ModifiersOf([event modifierFlags]),
                           0);
    }
}

- (void)flagsChanged:(NSEvent*)event
{
    if (owner == nullptr || owner->keyCallBack == nullptr)
    {
        return;
    }

    owner->keyCallBack(IXEN_KEY_DOWN,
                       (int)[event keyCode],
                       ModifiersOf([event modifierFlags]),
                       0);
}

- (void)insertText:(id)string replacementRange:(NSRange)replacement
{
    NSString* value = [string isKindOfClass:[NSAttributedString class]] ? [string string] : (NSString*)string;

    if (value == nil || owner == nullptr)
    {
        return;
    }

    BOOL composing = marked != nil;

    marked = nil;

    if (composing)
    {
        if (owner->imeCallBack != nullptr)
        {
            owner->imeCallBack(IXEN_IME_COMMIT, [value UTF8String], 0);
        }

        return;
    }

    if (owner->keyCallBack == nullptr)
    {
        return;
    }

    NSUInteger length = [value length];

    for (NSUInteger index = 0; index < length; index++)
    {
        unichar unit = [value characterAtIndex:index];

        owner->keyCallBack(IXEN_KEY_CHAR, (int)unit, 0, 0);
    }
}

- (void)setMarkedText:(id)string selectedRange:(NSRange)selected replacementRange:(NSRange)replacement
{
    NSString* value = [string isKindOfClass:[NSAttributedString class]] ? [string string] : (NSString*)string;

    if (value == nil)
    {
        value = @"";
    }

    marked = [value length] > 0 ? value : nil;
    markedSelection = selected;

    if (owner == nullptr || owner->imeCallBack == nullptr)
    {
        return;
    }

    if (marked == nil)
    {
        owner->imeCallBack(IXEN_IME_CANCEL, "", 0);

        return;
    }

    int caret = selected.location == NSNotFound
        ? (int)[value length]
        : (int)selected.location;

    owner->imeCallBack(IXEN_IME_UPDATE, [value UTF8String], caret);
}

- (void)unmarkText
{
    if (marked == nil)
    {
        return;
    }

    marked = nil;

    if (owner != nullptr && owner->imeCallBack != nullptr)
    {
        owner->imeCallBack(IXEN_IME_FINISH, "", 0);
    }
}

- (BOOL)hasMarkedText
{
    return marked != nil;
}

- (NSRange)markedRange
{
    return marked == nil ? NSMakeRange(NSNotFound, 0) : NSMakeRange(0, [marked length]);
}

- (NSRange)selectedRange
{
    return marked == nil ? NSMakeRange(NSNotFound, 0) : markedSelection;
}

- (NSAttributedString*)attributedSubstringForProposedRange:(NSRange)range actualRange:(NSRangePointer)actual
{
    return nil;
}

- (NSArray<NSAttributedStringKey>*)validAttributesForMarkedText
{
    return @[];
}

- (NSRect)firstRectForCharacterRange:(NSRange)range actualRange:(NSRangePointer)actual
{
    NSRect bounds = [self bounds];
    NSRect local = NSMakeRect(0, bounds.size.height, 0, 0);
    NSWindow* host = [self window];

    if (owner != nullptr && owner->hasTextRect)
    {
        local = NSMakeRect(owner->textX, owner->textY, owner->textWidth, owner->textHeight);
    }

    if (actual != nullptr)
    {
        *actual = range;
    }

    if (host == nil)
    {
        return local;
    }

    return [host convertRectToScreen:[self convertRect:local toView:nil]];
}

- (NSUInteger)characterIndexForPoint:(NSPoint)point
{
    return NSNotFound;
}

- (void)doCommandBySelector:(SEL)selector
{
}

- (NSDragOperation)draggingEntered:(id<NSDraggingInfo>)sender
{
    return [self dragOver:sender];
}

- (NSDragOperation)draggingUpdated:(id<NSDraggingInfo>)sender
{
    return [self dragOver:sender];
}

- (void)draggingExited:(id<NSDraggingInfo>)sender
{
    if (owner != nullptr && owner->dragCallBack != nullptr)
    {
        owner->dragCallBack(IXEN_DRAG_LEAVE, 0, 0, "");
    }
}

- (NSDragOperation)dragOver:(id<NSDraggingInfo>)sender
{
    if (owner == nullptr || owner->dragCallBack == nullptr)
    {
        return NSDragOperationCopy;
    }

    NSString* paths = [self pathsOf:sender];

    if (paths == nil)
    {
        return NSDragOperationNone;
    }

    NSPoint point = [self convertPoint:[sender draggingLocation] fromView:nil];
    CGFloat scale = [self scale];

    int accepted = owner->dragCallBack(IXEN_DRAG_OVER, (int)(point.x * scale), (int)(point.y * scale),
        [paths UTF8String]);

    return accepted ? NSDragOperationCopy : NSDragOperationNone;
}

- (BOOL)performDragOperation:(id<NSDraggingInfo>)sender
{
    if (owner == nullptr || owner->dropCallBack == nullptr)
    {
        return NO;
    }

    NSString* paths = [self pathsOf:sender];

    if (paths == nil)
    {
        return NO;
    }

    NSPoint point = [self convertPoint:[sender draggingLocation] fromView:nil];
    CGFloat scale = [self scale];

    owner->dropCallBack((int)(point.x * scale), (int)(point.y * scale), [paths UTF8String]);

    return YES;
}

- (NSString*)pathsOf:(id<NSDraggingInfo>)sender
{
    NSDictionary* options = @{ NSPasteboardURLReadingFileURLsOnlyKey: @YES };

    NSArray* urls = [[sender draggingPasteboard] readObjectsForClasses:@[ [NSURL class] ]
                                                               options:options];

    if (urls == nil || [urls count] == 0)
    {
        return nil;
    }

    NSMutableString* paths = [NSMutableString string];

    for (NSURL* url in urls)
    {
        NSString* path = [url path];

        if (path == nil)
        {
            continue;
        }

        if ([paths length] > 0)
        {
            [paths appendString:@"\n"];
        }

        [paths appendString:path];
    }

    return [paths length] == 0 ? nil : paths;
}

- (BOOL)isAccessibilityElement
{
    return NO;
}

- (NSAccessibilityRole)accessibilityRole
{
    return NSAccessibilityGroupRole;
}

- (NSArray*)accessibilityChildren
{
    if (owner == nullptr)
    {
        return @[];
    }

    if (owner->accessibilityAsked == 0)
    {
        owner->accessibilityAsked = 1;

        [self setNeedsDisplay:YES];
    }

    IxenAccessibleElement* root = AccessibilityElement(owner, owner->accessibilityRoot);

    return root == nil ? @[] : @[ root ];
}

- (id)accessibilityFocusedUIElement
{
    IxenAccessibleElement* focus = AccessibilityFocus(owner);

    return focus == nil ? (id)self : (id)focus;
}

@end

static void StopRunLoop()
{
    [NSApp stop:nil];

    NSEvent* wake = [NSEvent otherEventWithType:NSEventTypeApplicationDefined
                                       location:NSZeroPoint
                                  modifierFlags:0
                                      timestamp:0
                                   windowNumber:0
                                        context:nil
                                        subtype:0
                                          data1:0
                                          data2:0];

    [NSApp postEvent:wake atStart:YES];
}

static CGFloat IxenDistance(NSRect frame, NSRect screen)
{
    CGFloat dx = MAX(0, MAX(NSMinX(screen) - NSMaxX(frame), NSMinX(frame) - NSMaxX(screen)));
    CGFloat dy = MAX(0, MAX(NSMinY(screen) - NSMaxY(frame), NSMinY(frame) - NSMaxY(screen)));

    return dx * dx + dy * dy;
}

static NSScreen* IxenNearestScreen(NSRect frame)
{
    NSScreen* best = nil;
    CGFloat bestArea = 0;

    for (NSScreen* screen in [NSScreen screens])
    {
        NSRect overlap = NSIntersectionRect(frame, [screen frame]);
        CGFloat area = overlap.size.width * overlap.size.height;

        if (area > bestArea)
        {
            best = screen;
            bestArea = area;
        }
    }

    if (best != nil)
    {
        return best;
    }

    CGFloat bestDistance = CGFLOAT_MAX;

    for (NSScreen* screen in [NSScreen screens])
    {
        CGFloat distance = IxenDistance(frame, [screen frame]);

        if (distance < bestDistance)
        {
            best = screen;
            bestDistance = distance;
        }
    }

    return best;
}

static NSRect IxenClampFrame(NSRect frame, NSRect area)
{
    CGFloat width = MIN(frame.size.width, area.size.width);
    CGFloat height = MIN(frame.size.height, area.size.height);
    CGFloat top = MIN(NSMaxY(frame), NSMaxY(area));
    CGFloat x = MAX(NSMinX(area), MIN(NSMinX(frame), NSMaxX(area) - width));
    CGFloat y = MAX(NSMinY(area), top - height);

    return NSMakeRect(x, y, width, height);
}

@interface IxenWindowDelegate : NSObject <NSWindowDelegate>
{
@public
    IxenMacNative::NativeWindow* owner;
}
- (void)observe;
- (void)forget;
@end

@implementation IxenWindowDelegate

- (void)observe
{
    NSNotificationCenter* workspace = [[NSWorkspace sharedWorkspace] notificationCenter];

    [workspace addObserver:self
                  selector:@selector(workspaceWillSleep:)
                      name:NSWorkspaceWillSleepNotification
                    object:nil];
    [workspace addObserver:self
                  selector:@selector(workspaceDidWake:)
                      name:NSWorkspaceDidWakeNotification
                    object:nil];
    [[NSNotificationCenter defaultCenter] addObserver:self
                                             selector:@selector(screensDidChange:)
                                                 name:NSApplicationDidChangeScreenParametersNotification
                                               object:nil];
    [workspace addObserver:self
                  selector:@selector(preferencesDidChange:)
                      name:NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification
                    object:nil];
    [[NSNotificationCenter defaultCenter] addObserver:self
                                             selector:@selector(preferencesDidChange:)
                                                 name:NSSystemColorsDidChangeNotification
                                               object:nil];
}

- (void)forget
{
    [[[NSWorkspace sharedWorkspace] notificationCenter] removeObserver:self];
    [[NSNotificationCenter defaultCenter] removeObserver:self];
    owner = nullptr;
}

- (void)repaint
{
    if (owner != nullptr && owner->view != nullptr)
    {
        [(__bridge NSView*)owner->view setNeedsDisplay:YES];
    }
}

- (BOOL)windowShouldClose:(NSWindow*)sender
{
    return owner == nullptr || owner->closeCallBack == nullptr || owner->closeCallBack() != 0;
}

- (void)windowWillClose:(NSNotification*)notification
{
    StopRunLoop();
}

- (void)windowDidChangeOcclusionState:(NSNotification*)notification
{
    [self repaint];
}

- (void)windowDidDeminiaturize:(NSNotification*)notification
{
    [self repaint];
}

- (void)windowDidChangeBackingProperties:(NSNotification*)notification
{
    [self repaint];
}

- (void)windowDidEnterFullScreen:(NSNotification*)notification
{
    [self repaint];
}

- (void)windowDidExitFullScreen:(NSNotification*)notification
{
    [self repaint];
}

- (void)windowDidFailToEnterFullScreen:(NSWindow*)window
{
    [self repaint];
}

- (void)windowDidFailToExitFullScreen:(NSWindow*)window
{
    [self repaint];
}

- (void)workspaceWillSleep:(NSNotification*)notification
{
    if (owner != nullptr && owner->suspendCallBack != nullptr)
    {
        owner->suspendCallBack();
    }
}

- (void)preferencesDidChange:(NSNotification*)notification
{
    if (owner != nullptr && owner->preferencesCallBack != nullptr)
    {
        owner->preferencesCallBack();
    }
}

- (void)workspaceDidWake:(NSNotification*)notification
{
    [self repaint];
}

- (void)screensDidChange:(NSNotification*)notification
{
    if (owner == nullptr || owner->window == nullptr)
    {
        return;
    }

    NSWindow* window = (__bridge NSWindow*)owner->window;

    if ([window isMiniaturized] || [window isZoomed] || ([window styleMask] & NSWindowStyleMaskFullScreen) != 0)
    {
        return;
    }

    NSRect frame = [window frame];
    NSScreen* screen = IxenNearestScreen(frame);

    if (screen != nil)
    {
        NSRect clamped = IxenClampFrame(frame, [screen visibleFrame]);

        if (!NSEqualRects(clamped, frame))
        {
            [window setFrame:clamped display:YES];
        }
    }

    [self repaint];
}

@end

@interface IxenApplicationDelegate : NSObject <NSApplicationDelegate>
@end

@implementation IxenApplicationDelegate

- (NSApplicationTerminateReply)applicationShouldTerminate:(NSApplication*)sender
{
    for (NSWindow* window in [[NSApp windows] copy])
    {
        if ([window isVisible])
        {
            [window close];
        }
    }

    StopRunLoop();

    return NSTerminateCancel;
}

@end

static IxenApplicationDelegate* applicationDelegate = nil;

namespace IxenMacNative
{
    static void EnsureApplication()
    {
        [NSApplication sharedApplication];
        [NSApp setActivationPolicy:NSApplicationActivationPolicyRegular];

        if (applicationDelegate == nil)
        {
            applicationDelegate = [[IxenApplicationDelegate alloc] init];
            [NSApp setDelegate:applicationDelegate];
        }
    }

    NativeWindow* CreateNativeWindow(const char* title, int width, int height)
    {
        EnsureApplication();

        NativeWindow* result = new NativeWindow();

        result->surfaces[0] = nullptr;
        result->surfaces[1] = nullptr;
        result->front = -1;
        result->surfaceWidth = 0;
        result->surfaceHeight = 0;
        result->frame = nullptr;
        result->frameRowBytes = 0;
        result->paintCallBack = nullptr;
        result->pointerCallBack = nullptr;
        result->keyCallBack = nullptr;
        result->imeCallBack = nullptr;
        result->wheelCallBack = nullptr;
        result->dropCallBack = nullptr;
        result->accessibilityCallBack = nullptr;
        result->suspendCallBack = nullptr;
        result->preferencesCallBack = nullptr;
        result->dragCallBack = nullptr;
        result->closeCallBack = nullptr;
        result->hasTextRect = 0;
        result->metalLayer = nullptr;
        result->metalDevice = nullptr;
        result->metalQueue = nullptr;
        result->drawable = nullptr;
        result->accessibilityNodes = nullptr;
        result->accessibilityRoot = -1;
        result->accessibilityAsked = 0;
        result->windowDelegate = nullptr;

        NSRect frame = NSMakeRect(0, 0, width, height);

        NSWindowStyleMask style = NSWindowStyleMaskTitled
            | NSWindowStyleMaskClosable
            | NSWindowStyleMaskMiniaturizable
            | NSWindowStyleMaskResizable;

        NSWindow* window = [[NSWindow alloc] initWithContentRect:frame
                                                      styleMask:style
                                                        backing:NSBackingStoreBuffered
                                                          defer:NO];

        IxenContentView* view = [[IxenContentView alloc] initWithFrame:frame];

        view.wantsLayer = YES;
        view.layerContentsRedrawPolicy = NSViewLayerContentsRedrawDuringViewResize;
        view.layer.contentsGravity = kCAGravityTopLeft;

        view->owner = result;

        [window setCollectionBehavior:[window collectionBehavior] | NSWindowCollectionBehaviorFullScreenPrimary];
        [window setContentView:view];
        [window makeFirstResponder:view];
        [window setReleasedWhenClosed:NO];

        IxenWindowDelegate* delegate = [[IxenWindowDelegate alloc] init];

        delegate->owner = result;
        [delegate observe];
        [window setDelegate:delegate];
        result->windowDelegate = (void*)CFBridgingRetain(delegate);
        [window center];

        if (title != nullptr)
        {
            [window setTitle:[NSString stringWithUTF8String:title]];
        }

        result->window = (void*)CFBridgingRetain(window);
        result->view = (void*)CFBridgingRetain(view);

        return result;
    }

    int RunNativeWindow(NativeWindow* window)
    {
        if (window == nullptr)
        {
            return -1;
        }

        NSWindow* handle = (__bridge NSWindow*)window->window;

        [handle makeKeyAndOrderFront:nil];
        [NSApp activateIgnoringOtherApps:YES];
        [NSApp run];

        return 0;
    }

    void ReleaseNativeWindow(NativeWindow* window)
    {
        if (window == nullptr)
        {
            return;
        }

        if (window->view != nullptr)
        {
            IxenContentView* view = (IxenContentView*)CFBridgingRelease(window->view);

            view->owner = nullptr;
            window->view = nullptr;
        }

        if (window->accessibilityNodes != nullptr)
        {
            CFBridgingRelease(window->accessibilityNodes);
            window->accessibilityNodes = nullptr;
        }

        if (window->window != nullptr)
        {
            [(__bridge NSWindow*)window->window setDelegate:nil];
            CFBridgingRelease(window->window);
            window->window = nullptr;
        }

        if (window->windowDelegate != nullptr)
        {
            [(__bridge IxenWindowDelegate*)window->windowDelegate forget];
            CFBridgingRelease(window->windowDelegate);
            window->windowDelegate = nullptr;
        }

        ReleaseSurfaces(window);

        if (window->drawable != nullptr)
        {
            CFBridgingRelease(window->drawable);
        }

        if (window->metalLayer != nullptr)
        {
            CFBridgingRelease(window->metalLayer);
        }

        if (window->metalQueue != nullptr)
        {
            CFBridgingRelease(window->metalQueue);
        }

        if (window->metalDevice != nullptr)
        {
            CFBridgingRelease(window->metalDevice);
        }

        delete window;
    }

    void CloseNativeWindow(NativeWindow* window)
    {
        if (window == nullptr || window->window == nullptr)
        {
            return;
        }

        NSWindow* handle = (__bridge NSWindow*)window->window;

        dispatch_async(dispatch_get_main_queue(), ^{
            [handle close];
        });
    }

    void SetApplicationIcon(const void* bytes, int length)
    {
        if (bytes == nullptr || length <= 0)
        {
            return;
        }

        EnsureApplication();

        NSData* data = [NSData dataWithBytes:bytes length:(NSUInteger)length];
        NSImage* image = [[NSImage alloc] initWithData:data];

        if (image != nil)
        {
            [NSApp setApplicationIconImage:image];
        }
    }

    void SetNativeWindowTitle(NativeWindow* window, const char* title)
    {
        if (window == nullptr || title == nullptr)
        {
            return;
        }

        NSWindow* handle = (__bridge NSWindow*)window->window;

        [handle setTitle:[NSString stringWithUTF8String:title]];
    }

    int IsNativeWindowFullScreen(NativeWindow* window)
    {
        if (window == nullptr || window->window == nullptr)
        {
            return 0;
        }

        NSWindow* handle = (__bridge NSWindow*)window->window;

        return ([handle styleMask] & NSWindowStyleMaskFullScreen) != 0 ? 1 : 0;
    }

    void SetNativeWindowFullScreen(NativeWindow* window, int fullScreen)
    {
        if (window == nullptr || window->window == nullptr)
        {
            return;
        }

        NSWindow* handle = (__bridge NSWindow*)window->window;
        BOOL wanted = fullScreen != 0;

        dispatch_async(dispatch_get_main_queue(), ^{
            BOOL current = ([handle styleMask] & NSWindowStyleMaskFullScreen) != 0;

            if (current != wanted)
            {
                [handle toggleFullScreen:nil];
            }
        });
    }

    void ReleaseSurfaces(NativeWindow* window)
    {
        for (int index = 0; index < 2; index++)
        {
            if (window->surfaces[index] != nullptr)
            {
                CFRelease(window->surfaces[index]);
                window->surfaces[index] = nullptr;
            }
        }

        window->front = -1;
        window->surfaceWidth = 0;
        window->surfaceHeight = 0;
    }

    static IOSurfaceRef CreateSurface(int width, int height)
    {
        NSDictionary* properties = @{
            (id)kIOSurfaceWidth: @(width),
            (id)kIOSurfaceHeight: @(height),
            (id)kIOSurfaceBytesPerElement: @4,
            (id)kIOSurfacePixelFormat: @((unsigned int)'RGBA')
        };

        return IOSurfaceCreate((__bridge CFDictionaryRef)properties);
    }

    void EnsureSurfaces(NativeWindow* window, int width, int height)
    {
        if (window->surfaceWidth == width && window->surfaceHeight == height
            && window->surfaces[0] != nullptr && window->surfaces[1] != nullptr)
        {
            return;
        }

        ReleaseSurfaces(window);

        window->surfaces[0] = (void*)CreateSurface(width, height);
        window->surfaces[1] = (void*)CreateSurface(width, height);
        window->surfaceWidth = width;
        window->surfaceHeight = height;
    }

    int CreateNativeWindowMetal(NativeWindow* window, void** device, void** queue)
    {
        if (window == nullptr || window->view == nullptr)
        {
            return 0;
        }

        if (window->metalLayer == nullptr)
        {
            id<MTLDevice> created = MTLCreateSystemDefaultDevice();

            if (created == nil)
            {
                return 0;
            }

            id<MTLCommandQueue> commands = [created newCommandQueue];

            if (commands == nil)
            {
                return 0;
            }

            NSView* view = (__bridge NSView*)window->view;
            CAMetalLayer* metal = [CAMetalLayer layer];

            metal.device = created;
            metal.pixelFormat = MTLPixelFormatBGRA8Unorm;
            metal.framebufferOnly = NO;
            metal.contentsGravity = kCAGravityTopLeft;
            metal.presentsWithTransaction = YES;
            metal.frame = view.layer.bounds;
            metal.contentsScale = view.window != nil ? view.window.backingScaleFactor : 1;
            [view.layer addSublayer:metal];

            window->metalDevice = (void*)CFBridgingRetain(created);
            window->metalQueue = (void*)CFBridgingRetain(commands);
            window->metalLayer = (void*)CFBridgingRetain(metal);
        }

        *device = window->metalDevice;
        *queue = window->metalQueue;

        return 1;
    }

    void* NextNativeWindowDrawable(NativeWindow* window, int width, int height)
    {
        if (window == nullptr || window->metalLayer == nullptr)
        {
            return nullptr;
        }

        CAMetalLayer* metal = (__bridge CAMetalLayer*)window->metalLayer;

        metal.drawableSize = CGSizeMake(width, height);

        id<CAMetalDrawable> next = [metal nextDrawable];

        if (next == nil)
        {
            return nullptr;
        }

        window->drawable = (void*)CFBridgingRetain(next);

        return (__bridge void*)next.texture;
    }

    void PresentNativeWindowDrawable(NativeWindow* window)
    {
        if (window == nullptr || window->drawable == nullptr)
        {
            return;
        }

        id<CAMetalDrawable> next = (id<CAMetalDrawable>)CFBridgingRelease(window->drawable);
        id<MTLCommandQueue> commands = (__bridge id<MTLCommandQueue>)window->metalQueue;
        id<MTLCommandBuffer> buffer = [commands commandBuffer];

        window->drawable = nullptr;
        [buffer commit];
        [buffer waitUntilScheduled];
        [next present];
    }

    void* GetNativeWindowFrame(NativeWindow* window, int* rowBytes)
    {
        if (window == nullptr || window->frame == nullptr)
        {
            return nullptr;
        }

        if (rowBytes != nullptr)
        {
            *rowBytes = window->frameRowBytes;
        }

        return window->frame;
    }

    void InvalidateNativeWindow(NativeWindow* window)
    {
        if (window == nullptr || window->view == nullptr)
        {
            return;
        }

        NSView* view = (__bridge NSView*)window->view;

        dispatch_async(dispatch_get_main_queue(), ^{
            [view setNeedsDisplay:YES];
        });
    }

    unsigned int GetNativeWindowDpi(NativeWindow* window)
    {
        if (window == nullptr || window->window == nullptr)
        {
            return 96;
        }

        NSWindow* handle = (__bridge NSWindow*)window->window;

        return (unsigned int)([handle backingScaleFactor] * 96.0);
    }

    int IsNativeWindowPresentable(NativeWindow* window)
    {
        if (window == nullptr || window->window == nullptr)
        {
            return 0;
        }

        NSWindow* handle = (__bridge NSWindow*)window->window;

        if ([handle isMiniaturized] || ![handle isVisible])
        {
            return 0;
        }

        return ([handle occlusionState] & NSWindowOcclusionStateVisible) != 0 ? 1 : 0;
    }

    static bool _cursorHidden = false;

    static IxenContentView* ViewOf(NativeWindow* window)
    {
        if (window == nullptr || window->view == nullptr)
        {
            return nil;
        }

        return (__bridge IxenContentView*)window->view;
    }

    static void ShowCursorAgain()
    {
        if (!_cursorHidden)
        {
            return;
        }

        [NSCursor unhide];

        _cursorHidden = false;
    }

    void SetNativeWindowCursor(NativeWindow* window, int kind)
    {
        IxenContentView* view = ViewOf(window);

        if (kind == IXEN_CURSOR_HIDDEN)
        {
            if (!_cursorHidden)
            {
                [NSCursor hide];

                _cursorHidden = true;
            }

            return;
        }

        ShowCursorAgain();

        NSCursor* cursor = nil;

        switch (kind)
        {
        case IXEN_CURSOR_HAND: cursor = [NSCursor pointingHandCursor]; break;
        case IXEN_CURSOR_TEXT: cursor = [NSCursor IBeamCursor]; break;
        case IXEN_CURSOR_CROSSHAIR: cursor = [NSCursor crosshairCursor]; break;
        case IXEN_CURSOR_RESIZE_H: cursor = [NSCursor resizeLeftRightCursor]; break;
        case IXEN_CURSOR_RESIZE_V: cursor = [NSCursor resizeUpDownCursor]; break;
        case IXEN_CURSOR_MOVE: cursor = [NSCursor openHandCursor]; break;
        case IXEN_CURSOR_NOT_ALLOWED: cursor = [NSCursor operationNotAllowedCursor]; break;
        case IXEN_CURSOR_NO_DROP: cursor = [NSCursor operationNotAllowedCursor]; break;
        default: cursor = [NSCursor arrowCursor]; break;
        }

        if (view == nil)
        {
            [cursor set];

            return;
        }

        [view useCursor:cursor];
    }

    void SetNativeWindowCursorImage(NativeWindow* window, const void* bytes, int length,
        int hotspotX, int hotspotY)
    {
        IxenContentView* view = ViewOf(window);

        if (view == nil || bytes == nullptr || length <= 0)
        {
            return;
        }

        NSData* data = [NSData dataWithBytes:bytes length:(NSUInteger)length];
        NSImage* image = [[NSImage alloc] initWithData:data];

        if (image == nil)
        {
            return;
        }

        ShowCursorAgain();

        NSCursor* cursor = [[NSCursor alloc] initWithImage:image
                                                   hotSpot:NSMakePoint(hotspotX, hotspotY)];

        [view useCursor:cursor];
    }

    void SetNativeWindowTextRect(NativeWindow* window, int has, float x, float y, float width, float height)
    {
        if (window == nullptr)
        {
            return;
        }

        window->hasTextRect = has;
        window->textX = x;
        window->textY = y;
        window->textWidth = width;
        window->textHeight = height;
    }

    void SetNativeWindowAcceptsFiles(NativeWindow* window, int accepts)
    {
        if (window == nullptr || window->view == nullptr)
        {
            return;
        }

        IxenContentView* view = (__bridge IxenContentView*)window->view;

        if (accepts != 0)
        {
            [view registerForDraggedTypes:@[ NSPasteboardTypeFileURL ]];
        }
        else
        {
            [view unregisterDraggedTypes];
        }
    }

    static std::string _pasteboardText;

    const char* GetPasteboardText()
    {
        NSPasteboard* board = [NSPasteboard generalPasteboard];
        NSString* value = [board stringForType:NSPasteboardTypeString];

        if (value == nil)
        {
            _pasteboardText.clear();

            return nullptr;
        }

        _pasteboardText.assign([value UTF8String]);

        return _pasteboardText.c_str();
    }

    void SetPasteboardText(const char* text)
    {
        if (text == nullptr)
        {
            return;
        }

        NSPasteboard* board = [NSPasteboard generalPasteboard];

        [board clearContents];
        [board setString:[NSString stringWithUTF8String:text] forType:NSPasteboardTypeString];
    }

    static long _nextTimer = 1;
    static std::map<long, NSTimer*> _timers;

    long ScheduleCallBack(int delayMilliseconds, int repeat, TimerCallBack callBack)
    {
        if (callBack == nullptr)
        {
            return 0;
        }

        long identifier = _nextTimer++;
        NSTimeInterval interval = delayMilliseconds / 1000.0;

        NSTimer* timer = [NSTimer scheduledTimerWithTimeInterval:interval
                                                         repeats:(repeat != 0)
                                                           block:^(NSTimer* fired) {
            if (repeat == 0)
            {
                _timers.erase(identifier);
            }

            callBack(identifier);
        }];

        _timers[identifier] = timer;

        return identifier;
    }

    void CancelCallBack(long identifier)
    {
        std::map<long, NSTimer*>::iterator found = _timers.find(identifier);

        if (found == _timers.end())
        {
            return;
        }

        [found->second invalidate];

        _timers.erase(found);
    }

    int PrefersReducedMotion()
    {
        return [[NSWorkspace sharedWorkspace] accessibilityDisplayShouldReduceMotion] ? 1 : 0;
    }

    int PrefersHighContrast()
    {
        return [[NSWorkspace sharedWorkspace] accessibilityDisplayShouldIncreaseContrast] ? 1 : 0;
    }

    static int Flatten(NSColor* color, NSColor* ground)
    {
        NSColorSpace* space = [NSColorSpace sRGBColorSpace];
        NSColor* top = [color colorUsingColorSpace:space];
        NSColor* under = [ground colorUsingColorSpace:space];

        if (top == nil)
        {
            return -1;
        }

        CGFloat alpha = [top alphaComponent];
        CGFloat red = [top redComponent] * alpha;
        CGFloat green = [top greenComponent] * alpha;
        CGFloat blue = [top blueComponent] * alpha;

        if (under != nil && alpha < 1)
        {
            red += [under redComponent] * (1 - alpha);
            green += [under greenComponent] * (1 - alpha);
            blue += [under blueComponent] * (1 - alpha);
        }

        int r = (int)lround(MIN(1, MAX(0, red)) * 255);
        int g = (int)lround(MIN(1, MAX(0, green)) * 255);
        int b = (int)lround(MIN(1, MAX(0, blue)) * 255);

        return (r << 16) | (g << 8) | b;
    }

    void GetSystemColors(int* colors, int count)
    {
        if (colors == nullptr || count <= 0)
        {
            return;
        }

        for (int index = 0; index < count; index++)
        {
            colors[index] = -1;
        }

        [NSApplication sharedApplication];

        void (^read)(void) = ^{
            NSColor* ground = [NSColor windowBackgroundColor];
            NSArray<NSColor*>* list = @[
                ground,
                [NSColor labelColor],
                [NSColor controlColor],
                [NSColor controlTextColor],
                [NSColor selectedContentBackgroundColor],
                [NSColor alternateSelectedControlTextColor],
                [NSColor disabledControlTextColor]
            ];

            for (int index = 0; index < count && index < (int)[list count]; index++)
            {
                NSColor* under = index == 5 ? [NSColor selectedContentBackgroundColor] : ground;

                colors[index] = Flatten(list[index], under);
            }
        };

        [[NSApp effectiveAppearance] performAsCurrentDrawingAppearance:read];
    }

    static NSRect AccessibilityFrameOf(IxenContentView* view, int x, int y, int width, int height)
    {
        NSWindow* handle = [view window];

        if (handle == nil)
        {
            return NSZeroRect;
        }

        CGFloat scale = [handle backingScaleFactor];

        if (scale <= 0)
        {
            scale = 1.0;
        }

        NSRect local = NSMakeRect(x / scale, y / scale, width / scale, height / scale);

        return [handle convertRectToScreen:[view convertRect:local toView:nil]];
    }

    int IsAccessibilityActive(NativeWindow* window)
    {
        if (window == nullptr)
        {
            return 0;
        }

        if (window->accessibilityAsked != 0)
        {
            return 1;
        }

        return [[NSWorkspace sharedWorkspace] isVoiceOverEnabled] ? 1 : 0;
    }

    void UpdateAccessibilityNode(NativeWindow* window, int identifier, int parent, const char* role,
        int states, int actions, int toggle, int x, int y, int width, int height,
        const char* name, const char* value, const char* help)
    {
        NSMutableDictionary* nodes = AccessibilityNodes(window, true);
        IxenContentView* view = ViewOf(window);

        if (nodes == nil || view == nil)
        {
            return;
        }

        NSNumber* key = [NSNumber numberWithInt:identifier];
        IxenAccessibleElement* element = [nodes objectForKey:key];

        if (element == nil)
        {
            element = [[IxenAccessibleElement alloc] init];

            element->owner = window;
            element->identifier = identifier;

            [nodes setObject:element forKey:key];
        }

        element->parent = parent;
        element->actions = actions;
        element->toggle = toggle;
        element->focused = (states & IXEN_AXS_FOCUSED) != 0;
        element->text = value == nullptr ? nil : [NSString stringWithUTF8String:value];

        [element setAccessibilityElement:YES];
        [element setAccessibilityRole:(role == nullptr
            ? NSAccessibilityUnknownRole
            : (NSAccessibilityRole)[NSString stringWithUTF8String:role])];
        [element setAccessibilityLabel:(name == nullptr
            ? nil
            : [NSString stringWithUTF8String:name])];
        [element setAccessibilityHelp:(help == nullptr
            ? nil
            : [NSString stringWithUTF8String:help])];
        [element setAccessibilityEnabled:(states & IXEN_AXS_DISABLED) == 0];
        [element setAccessibilitySelected:(states & IXEN_AXS_SELECTED) != 0];
        [element setAccessibilityFrame:AccessibilityFrameOf(view, x, y, width, height)];
    }

    void CommitAccessibility(NativeWindow* window, int root, const int* order, int count)
    {
        NSMutableDictionary* nodes = AccessibilityNodes(window, false);
        IxenContentView* view = ViewOf(window);

        if (nodes == nil || view == nil || order == nullptr)
        {
            return;
        }

        NSMutableDictionary* kept = [NSMutableDictionary dictionary];
        NSMutableDictionary* children = [NSMutableDictionary dictionary];

        for (int index = 0; index < count; index++)
        {
            NSNumber* key = [NSNumber numberWithInt:order[index]];
            IxenAccessibleElement* element = [nodes objectForKey:key];

            if (element != nil)
            {
                [kept setObject:element forKey:key];
                [children setObject:[NSMutableArray array] forKey:key];
            }
        }

        for (int index = 0; index < count; index++)
        {
            NSNumber* key = [NSNumber numberWithInt:order[index]];
            IxenAccessibleElement* element = [kept objectForKey:key];

            if (element == nil)
            {
                continue;
            }

            NSNumber* above = [NSNumber numberWithInt:element->parent];
            NSMutableArray* siblings = [children objectForKey:above];

            if (siblings == nil)
            {
                [element setAccessibilityParent:view];
                continue;
            }

            [element setAccessibilityParent:[kept objectForKey:above]];
            [siblings addObject:element];
        }

        for (NSNumber* key in kept)
        {
            IxenAccessibleElement* element = [kept objectForKey:key];

            [element setAccessibilityChildren:[children objectForKey:key]];
        }

        void* previous = window->accessibilityNodes;

        window->accessibilityNodes = (void*)CFBridgingRetain(kept);
        window->accessibilityRoot = root;

        if (previous != nullptr)
        {
            CFBridgingRelease(previous);
        }
    }

    void NotifyAccessibility(NativeWindow* window, int identifier, int kind, const char* text)
    {
        IxenAccessibleElement* element = AccessibilityElement(window, identifier);

        if (element == nil)
        {
            return;
        }

        switch (kind)
        {
            case IXEN_AXN_VALUE:
                NSAccessibilityPostNotification(element, NSAccessibilityValueChangedNotification);
                break;

            case IXEN_AXN_TITLE:
                NSAccessibilityPostNotification(element, NSAccessibilityTitleChangedNotification);
                break;

            case IXEN_AXN_FOCUS:
                NSAccessibilityPostNotification(element,
                    NSAccessibilityFocusedUIElementChangedNotification);
                break;

            case IXEN_AXN_LAYOUT:
                NSAccessibilityPostNotification(element, NSAccessibilityLayoutChangedNotification);
                break;

            case IXEN_AXN_ANNOUNCE:
            case IXEN_AXN_ANNOUNCE_URGENT:
            {
                if (text == nullptr)
                {
                    break;
                }

                NSString* spoken = [NSString stringWithUTF8String:text];

                if (spoken == nil || [spoken length] == 0)
                {
                    break;
                }

                NSAccessibilityPriorityLevel priority = kind == IXEN_AXN_ANNOUNCE_URGENT
                    ? NSAccessibilityPriorityHigh
                    : NSAccessibilityPriorityMedium;

                NSAccessibilityPostNotificationWithUserInfo(NSApp,
                    NSAccessibilityAnnouncementRequestedNotification,
                    @{ NSAccessibilityAnnouncementKey: spoken,
                       NSAccessibilityPriorityKey: [NSNumber numberWithInteger:priority] });
                break;
            }
        }
    }
}
