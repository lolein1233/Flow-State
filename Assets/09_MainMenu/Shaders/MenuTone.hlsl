#ifndef FLOWSTATE_MENU_TONE
#define FLOWSTATE_MENU_TONE
// The project tonemapper (ACES) crushes flat print colours. This is its measured inverse for linear 0-0.65 output,
// so artwork reaches the screen as painted while the can keeps the shared grade.
// shortcut: fitted to the current default volume profile, refit if the menu tonemapping changes.
float3 PrintTone(float3 colour)
{
 colour=max(colour,0);
 // The grade tops out at .65: scale instead of clipping so orange stays orange.
 colour*=min(1,.65/max(.65,max(colour.r,max(colour.g,colour.b))));
 return .48*sqrt(colour)+colour*(.05+1.25*colour);
}
#endif
