#!/usr/bin/env python3
# This script recursively lists all files and directories in a folder structure.
# It creates a markdown file called 'Contents.md' for each folder being analyzed.

"""
listme.py - Recursively lists all files in the current working directory structure
and creates a markdown file for each folder called 'Contents.md'.

Usage:
    python listme.py [--path PATH]

Without arguments, it scans the current working directory.
With --path PATH, it scans that specific directory.
"""

# Import required libraries
import argparse
import os
from datetime import datetime


def create_contents_md(folder_path: str) -> None:
    # This function generates a markdown content string listing all files and subfolders
    """
    Create a markdown file listing all files and subfolders in the given folder.
    
    Args:
        folder_path: Absolute path to the folder to analyze
    """
    # Build the markdown content string for each folder's Contents.md file
    md_content = f"""# Contents of `{folder_path}`

**Created:** {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}

## Overview

This folder contains {len(os.listdir(folder_path))} items:
- **Files**: {sum(1 for _ in os.scandir(folder_path) if _.is_file())}
- **Subdirectories**: {sum(1 for _ in os.scandir(folder_path) if _.is_dir())}

---

## Files

| Name | Size | Type | Description |
|------|------|------|-------------|
"""
    
    # Iterate through all items in the folder to gather details
    try:
        # List all top-level items in the folder
        items = os.listdir(folder_path)
        
        for item in items:
            file_path = os.path.join(folder_path, item)
            
            # Process regular files by getting their size and formatting it
            if os.path.isfile(file_path):
                try:
                    # Get the file size in bytes
                    size = os.path.getsize(file_path)
                    # Format the size into a human-readable string using helper function
                    size_formatted = format_size(size)
                except OSError:
                    # Handle files we cannot read, use placeholder
                    size_formatted = "N/A"
                
                # Determine file type and create a description based on the extension
                file_extension = os.path.splitext(item)[1].lower()
                file_type = f".{file_extension}" if file_extension else "(no extension)"
                
                # Create human-readable description based on filename pattern
                description = ""
                if len(item) > 50:
                    # For very long filenames, truncate to avoid excessive column width
                    description = f"... {item[50:]}..."
                elif item.endswith(".py"):
                    description = "Python source file"
                elif item.endswith(".html") or item.endswith(".htm"):
                    description = "HTML document"
                elif item.endswith(".css"):
                    description = "CSS stylesheet"
                elif item.endswith(".js"):
                    description = "JavaScript source file"
                elif item.endswith(".json"):
                    description = "JSON data file"
                elif item.endswith(".md"):
                    description = "Markdown document"
                elif item.endswith(".txt"):
                    description = "Text file"
                elif item.endswith(".env"):
                    description = "Environment configuration file"
                elif item.endswith(".sh"):
                    description = "Shell script"
                elif item.endswith(".bat"):
                    description = "Batch script (Windows)"
                elif item.endswith(".dll"):
                    description = "Dynamic Link Library"
                elif item.endswith(".exe"):
                    description = "Executable file"
                else:
                    # For unrecognized file types, show the extension as-is
                    description = f"File of type {file_type}"
                
                # Append formatted markdown table row for this file
                md_content += f"| {item} | {size_formatted} | {file_type} | {description} |\n"
            
            # Handle directories by counting items recursively
            elif item.endswith(os.sep) and len(item) > 4:
                subfolder = os.path.basename(folder_path)
                if item != "":
                    # Add directory entry to table with recursive count from helper function
                    md_content += f"| `{item}` | N/A | Directory | Contains {get_subdir_count(folder_path, item)} items |\n"
                
                # Recursively create markdown file for subdirectories (handled later)
                pass
            
            else:
                # Skip symlinks and special files that are neither regular files nor directories
                continue
        
        # Count total subdirectories to include in the overview section
        subdir_count = sum(1 for _ in os.scandir(folder_path) if _.is_dir())
        
        # Append directory count row to table after file entries are added
        md_content += f"| `{subdir_count} directories` | N/A | Directory | Contains items recursively |\n"
    
    except OSError as e:
        # Handle errors by appending error message in markdown format
        md_content += f"\n> [!ERROR]\nFailed to scan folder: {e}\n"
    
    # Add file count to table (after processing files separately)
    file_count = sum(1 for _ in os.scandir(folder_path) if _.is_file())
    md_content += f"| `{file_count} files` | N/A | Directory | Contains items recursively |\n"
    
    # Append subsection about subdirectories after processing main folder entries
    md_content += """

---

## Subdirectories and Their Contents

| Folder | Item Count | Description |
|--------|------------|-------------|
"""
    
    # Walk through all subdirectories recursively using os.walk
    try:
        for root, dir_names, file_names in os.walk(folder_path):
            # Count files and directories at this level of the hierarchy
            file_count = sum(1 for f in file_names if os.path.isfile(os.path.join(root, f)))
            dir_count = len(dir_names)  # dir_names is a list at each level of the walk
            
            total_items = file_count + dir_count - 1
            md_content += f"| `{os.path.basename(root)}` | {total_items} items | Contains files and nested subfolders |\n"
    
    except OSError:
        # Ignore any errors encountered during directory traversal
        pass
    
    # Write the complete markdown content to Contents.md file in the target folder
    output_path = os.path.join(folder_path, "Contents.md")
    with open(output_path, 'w', encoding='utf-8') as f:
        f.write(md_content)
    
    # Print confirmation message showing which folder was processed and where output was created
    print(f"Created `{output_path}` for folder `{folder_path}`")


# Main entry point: Creates markdown files for directories and handles command-line arguments

def main():
    """Main entry point for listme.py"""
    
    # Create argument parser to handle command-line options
    parser = argparse.ArgumentParser(
        description="Create markdown content files for directories"
    )
    parser.add_argument(
        '--path', '-p', 
        type=str, 
        default=None,
        help='Path to the directory to analyze (default: current working directory)'
    )
    
    # Parse command-line arguments into an args object
    args = parser.parse_args()
    
    # Determine which folder to analyze based on user input or current directory
    if args.path and os.path.isdir(args.path):
        # User provided a valid path, use that folder
        folder_path = os.path.abspath(args.path)
        print(f"Analyzing directory: {folder_path}")
    else:
        # Use the current working directory as default
        folder_path = os.getcwd()
        print(f"Analyzing current working directory: {os.getcwd()}")
    
    # Call the function to generate Contents.md for the specified folder
    create_contents_md(folder_path)


# Helper function: Format byte size into human-readable string (e.g., "1.5 MB", "1024 KB")

def format_size(size_bytes: int) -> str:
    """
    Format bytes into human-readable string (KB, MB, GB).
    
    Args:
        size_bytes: Size in bytes
        
    Returns:
        Human-readable size string
    """
    if size_bytes < 1024:
        return f"{size_bytes} B"
    elif size_bytes < 1024 ** 2:
        return f"{size_bytes / 1024:.2f} KB"
    elif size_bytes < 1024 ** 3:
        return f"{size_bytes / (1024 ** 2):.2f} MB"
    else:
        return f"{size_bytes / (1024 ** 3):.2f} GB"


# Helper function: Get total item count in a subdirectory recursively (files + directories)

def get_subdir_count(parent_path: str, subfolder_name: str) -> int:
    """
    Get total item count in a subdirectory including all nested folders.
    
    Args:
        parent_path: Path to the parent folder
        subfolder_name: Name of the subfolder
        
    Returns:
        Total number of items in the subfolder (files + directories)
    """
    # Construct the full path to the subdirectory
    subpath = os.path.join(parent_path, subfolder_name)
    if not os.path.exists(subpath):
        return 0
    
    count = 0
    try:
        # Use os.walk to traverse all directories in the subpath recursively
        for root, dirs, files in os.walk(subpath):
            # Count all files at this directory level
            count += len(files)
            # Also count all directories at this directory level
            count += (len(dirs) if dirs else 0)
    except OSError:
        # Silently ignore any OS errors encountered during traversal
        pass
    
    return count


# Check if this script is executed directly (not imported as a module)
if __name__ == "__main__":
    main()


# End of file
