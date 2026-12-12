#ifndef _FILE_CHOOSER_H_
#define _FILE_CHOOSER_H_

int FileChooser_Pick(const char* parent, int kind, const char* title, const char* filters,
    const char* startFolder, const char* suggestedName, char** result);

#endif
